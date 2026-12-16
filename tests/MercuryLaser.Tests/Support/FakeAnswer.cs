using System.Net;

namespace MercuryLaser.Tests.Support;

/// <summary>What <see cref="FakeLightBurnApi.ByPath"/> answers for one path.</summary>
internal sealed record FakeAnswer(string Path, HttpStatusCode Status, string Json);
