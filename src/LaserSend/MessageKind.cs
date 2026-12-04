namespace LaserSend;

/// <summary>What sort of message a colored strip is showing. Decides its colors.</summary>
internal enum MessageKind
{
    Neutral,
    Ready,
    Good,
    Warning,
    Error,
}
