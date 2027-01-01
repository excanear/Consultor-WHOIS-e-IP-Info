using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>Servidor WHOIS local: os testes não dependem da internet.</summary>
public sealed class FakeWhoisServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<string, NetworkStream, Task> _reply;

    public List<string> Queries { get; } = new();
    public string Address => "127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port;

    public FakeWhoisServer(Func<string, NetworkStream, Task> reply)
    {
        _reply = reply;
        _listener.Start();
        _ = ServeAsync();
    }

    public FakeWhoisServer(Func<string, string> reply)
        : this(async (q, s) => await s.WriteAsync(Encoding.UTF8.GetBytes(reply(q)))) { }

    private async Task ServeAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, leaveOpen: true);
                var query = await reader.ReadLineAsync() ?? "";
                Queries.Add(query);
                await _reply(query, stream);
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or IOException) { }
    }

    public void Dispose() => _listener.Stop();
}
