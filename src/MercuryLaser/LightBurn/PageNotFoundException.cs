namespace MercuryLaser.LightBurn;

/// <summary>
/// A page was asked for that the LightBurn file does not have: a page number past the last
/// page, or a page that was deleted since it was chosen. The message is written for the person.
/// </summary>
public sealed class PageNotFoundException(string message) : InvalidOperationException(message);
