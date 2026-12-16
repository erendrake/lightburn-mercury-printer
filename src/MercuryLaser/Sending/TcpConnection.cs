using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>Opens a connection with timeouts short enough that a person is not left waiting.</summary>
internal static class TcpConnection
{
    /// <summary>How long one try waits for the other end to answer.</summary>
    public static readonly TimeSpan ConnectPatience = TimeSpan.FromSeconds(8);

    /// <exception cref="SendFailedException">Nothing could be reached. Nothing was sent.</exception>
    public static TcpClient Open(string host, int port)
    {
        TcpClient client = new() { SendTimeout = 20000, ReceiveTimeout = 20000 };
        try
        {
            if (client.ConnectAsync(host, port).Wait(ConnectPatience)) return client;
        }
        catch (AggregateException e)
        {
            // Say where we were going and what that means, in our own words. The system's
            // own text ("A connection attempt failed because the connected party...") is no
            // help to the person reading it, so it goes to the log instead.
            client.Dispose();
            SocketException? cause = e.InnerException as SocketException;
            (string reason, bool worthRetrying) = Reason(cause);
            throw new SendFailedException($"Could not reach {host} on port {port}. {reason}",
                nothingWasSent: true, worthRetrying,
                detail: cause is null ? e.InnerException?.Message ?? e.Message : $"{cause.SocketErrorCode}: {cause.Message}",
                inner: e.InnerException);
        }
        client.Dispose();
        throw new SendFailedException($"Could not reach {host} on port {port}. {NothingAnswered}",
            nothingWasSent: true, worthRetrying: true,
            detail: $"no answer within {ConnectPatience.TotalSeconds:0} seconds");
    }

    private const string NothingAnswered =
        "Nothing answered at that address. Check that the print server is switched on, and that the address " +
        "under Settings is the print server's.";

    /// <summary>What a failed connection means, what to do about it, and whether waiting may help.</summary>
    private static (string Reason, bool WorthRetrying) Reason(SocketException? error) => error?.SocketErrorCode switch
    {
        SocketError.ConnectionRefused =>
            ("Something answered at that address, but it does not take jobs there. The address under Settings " +
             "may belong to another machine, or the send method may be wrong for this print server.", false),
        SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain =>
            ("That name could not be found on the network. Check the address under Settings.", false),
        _ => (NothingAnswered, true),
    };
}
