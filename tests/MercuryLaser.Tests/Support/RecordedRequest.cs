namespace MercuryLaser.Tests.Support;

/// <summary>One HTTP request that reached <see cref="FakeLightBurnApi"/>.</summary>
/// <param name="Method">GET or POST.</param>
/// <param name="Path">The path asked for, such as "/api/project".</param>
/// <param name="Authorization">The whole Authorization header, or null if there was none.</param>
/// <param name="ContentType">The body's media type, or null if there was no body.</param>
/// <param name="Body">The request body as text.</param>
internal sealed record RecordedRequest(string Method, string Path, string? Authorization, string? ContentType, string Body);
