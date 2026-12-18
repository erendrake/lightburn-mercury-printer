namespace MercuryLaser.Experiments;

/// <summary>
/// Keeps a step's job in step with fields that are typed into (the stamp test's boxes). The
/// window builds the job only after typing pauses, so between a change and the rebuild the job
/// on hand is for the old text: it must not be sent. A rebuild that comes due while a job is
/// going out waits until the send is over, so the job being sent and its status are left alone.
/// </summary>
public sealed class FieldEditGate
{
    private bool _stale;        // a field changed since the job on hand was built
    private bool _owed;         // a rebuild came due while sending

    /// <summary>A field changed, this moment: the job on hand no longer matches the fields.</summary>
    public void Edited() => _stale = true;

    /// <summary>
    /// Typing has paused and the job should be built again. True when it may be built now;
    /// false while sending, in which case <see cref="SendFinished"/> says to build it later.
    /// </summary>
    public bool RebuildDue(bool sending)
    {
        if (!sending) return true;
        _owed = true;
        return false;
    }

    /// <summary>The job was built from the fields as they are now.</summary>
    public void Rebuilt()
    {
        _stale = false;
        _owed = false;
    }

    /// <summary>The send is over. True when a rebuild came due during it and should run now.</summary>
    public bool SendFinished() => _owed;

    /// <summary>Whether a job that is otherwise ready may be sent: not while the fields are ahead of it.</summary>
    public bool MaySend(bool jobReady) => jobReady && !_stale;
}
