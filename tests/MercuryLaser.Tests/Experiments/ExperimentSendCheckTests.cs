using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Experiments;

public sealed class ExperimentSendCheckTests : IDisposable
{
    private const string Target = "192.168.1.43 (LPR queue PS-1A2B3C-P1)";
    private readonly string _folder = Directory.CreateTempSubdirectory("sendcheck-").FullName;
    private readonly DateTimeOffset _now = new(2026, 12, 17, 15, 41, 0, TimeSpan.FromHours(-7));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SendLog Log() => new(Path.Combine(_folder, "sent"), () => _now);

    private static LaserJob Job(int number = 11)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        ExperimentContext context = new(new LaserSettings(), ExperimentValues.Defaults(experiment));
        return experiment.Steps.First(s => s.Build is not null).BuildJob(context);
    }

    [Fact]
    public void A_new_job_within_the_limits_is_sent()
    {
        SendDecision decision = ExperimentSendCheck.Decide(Job(), new ExperimentLimits(), new LastSentJob(), Log());

        Assert.Equal(SendDecisionKind.Send, decision.Kind);
    }

    [Fact]
    public void A_job_past_the_limits_is_refused_and_says_to_tell_Chris()
    {
        LaserJob job = Job();
        LastSentJob window = new();
        window.Remember(job.Bytes, _now);       // a repeat as well: the limits still come first

        SendDecision decision = ExperimentSendCheck.Decide(job, new ExperimentLimits(MaxPower: 1, MaxSpeed: 1), window, Log());

        Assert.Equal(SendDecisionKind.Refuse, decision.Kind);
        Assert.StartsWith("This step runs at ", decision.Message);
        Assert.EndsWith(" in experiments.json. Tell Chris.", decision.Message);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(decision.Message, "Tell Chris"));
        Assert.Equal(decision.Message, ExperimentSendCheck.LimitRefusal(job, new ExperimentLimits(MaxPower: 1, MaxSpeed: 1)));
    }

    [Fact]
    public void A_check_sentence_that_already_says_Tell_Chris_is_not_followed_by_a_second_one()
    {
        string? refusal = ExperimentSendCheck.LimitRefusal(Job(), new ExperimentLimits(MaxPower: 100, MaxSpeed: double.NaN));

        Assert.Equal("The limits in experiments.json cannot be used to check this step. Tell Chris.", refusal);
    }

    [Fact]
    public void Both_kinds_together_say_Tell_Chris_once_at_the_end()
    {
        string refusal = ExperimentSendCheck.LimitRefusal(Job(), new ExperimentLimits(MaxPower: 1, MaxSpeed: double.NaN))!;

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(refusal, "Tell Chris"));
        Assert.EndsWith(" in experiments.json. Tell Chris.", refusal);
        Assert.StartsWith("The limits in experiments.json cannot be used to check this step. This step runs at power ", refusal);
    }

    [Fact]
    public void Within_the_limits_there_is_no_refusal()
    {
        Assert.Null(ExperimentSendCheck.LimitRefusal(Job(), new ExperimentLimits()));
    }

    [Fact]
    public void The_same_job_this_window_just_sent_asks_the_repeat_question()
    {
        LaserJob job = Job();
        LastSentJob window = new();
        window.Remember(job.Bytes, _now);

        SendDecision decision = ExperimentSendCheck.Decide(job, new ExperimentLimits(), window, Log());

        Assert.Equal(SendDecisionKind.Ask, decision.Kind);
        Assert.Equal(SendConcerns.Question([SendConcerns.SentAgain(_now)]), decision.Message);
    }

    [Fact]
    public void The_same_job_as_the_last_send_in_the_log_asks_even_from_a_new_window_and_hours_later()
    {
        LaserJob job = Job();
        DateTimeOffset earlier = _now.AddHours(-3);
        new SendLog(Path.Combine(_folder, "sent"), () => earlier).Record("Experiment 11, step 1", job.Bytes, "", Target, sent: true, "Sent");

        SendDecision decision = ExperimentSendCheck.Decide(job, new ExperimentLimits(), new LastSentJob(), Log());

        Assert.Equal(SendDecisionKind.Ask, decision.Kind);
        Assert.Equal(SendConcerns.Question([SendConcerns.SentAgain(earlier)]), decision.Message);
    }

    [Fact]
    public void A_failed_send_or_a_different_job_sent_since_is_not_a_repeat()
    {
        LaserJob job = Job();
        SendLog log = Log();
        log.Record("Experiment 11, step 1", job.Bytes, "", Target, sent: false, "No answer");
        Assert.Equal(SendDecisionKind.Send, ExperimentSendCheck.Decide(job, new ExperimentLimits(), new LastSentJob(), log).Kind);

        log.Record("Experiment 11, step 1", job.Bytes, "", Target, sent: true, "Sent");
        log.Record("Experiment 1, step 1", Job(1).Bytes, "", Target, sent: true, "Sent");
        Assert.Equal(SendDecisionKind.Send, ExperimentSendCheck.Decide(job, new ExperimentLimits(), new LastSentJob(), log).Kind);
    }

    [Fact]
    public void Experiment_11_is_the_only_one_whose_steps_send_the_same_job_and_it_says_so()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            ExperimentContext context = new(new LaserSettings(), ExperimentValues.Defaults(experiment));
            byte[]? previous = null;
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                ExperimentStep step = experiment.Steps[i];
                if (step.Build is null) continue;
                byte[] bytes = step.BuildJob(context).Bytes;
                bool same = previous is not null && previous.AsSpan().SequenceEqual(bytes);
                bool warned = step.SetUp.Any(line => line.Contains("send the same job again") && line.Contains("Click Yes"));
                Assert.True(same == warned, $"Experiment {experiment.Number}, step {i + 1}: repeat {same}, setup warns {warned}.");
                previous = bytes;
            }
        }
    }
}
