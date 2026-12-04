namespace MercuryLaser.Sending;

/// <summary>What came back when a print server was asked whether it knows a queue.</summary>
public enum QueueAnswer
{
    /// <summary>It answered the way a print server does and accepted the queue name.</summary>
    Accepted,

    /// <summary>It answered, but not with "yes": the queue name is wrong, or it is not a print server.</summary>
    Refused,

    /// <summary>It took the connection and then said nothing, or hung up. Not a print server.</summary>
    NoAnswer,
}
