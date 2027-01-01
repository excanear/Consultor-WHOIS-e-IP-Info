using System.Net.Sockets;
using System.Text;

public class WhoisClient
{
    private const int MaxReferrals = 3;

    private static readonly Dictionary<string, string> KnownServers = new()
    {
        {"com", "whois.verisign-grs.com"},
        {"net", "whois.verisign-grs.com"},
        {"org", "whois.pir.org"},
        {"br", "whois.registro.br"},
        {"io", "whois.nic.io"}
    };

    private readonly Func<string, Task<string>> _rdapFallback;
    private readonly string _rootServer;
    private readonly TimeSpan _timeout;

    /// <param name="rdapFallback">Consulta usada nos TLDs que não têm mais servidor WHOIS.</param>
    /// <param name="rootServer">Servidor que indica o responsável por cada TLD ou faixa de IP.</param>
    /// <param name="timeout">Limite por servidor consultado (padrão: 15 s).</param>
    public WhoisClient(Func<string, Task<string>> rdapFallback, string rootServer = "whois.iana.org", TimeSpan? timeout = null)
    {
        _rdapFallback = rdapFallback;
        _rootServer = rootServer;
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
    }

    public Task<string> QueryAsync(QueryTarget target) =>
        target.Ip is null ? QueryDomainAsync(target.Value) : QueryIpAsync(target.Value);

    private async Task<string> QueryDomainAsync(string domain)
    {
        // Sem ponto é o próprio TLD, e quem responde por ele é a IANA.
        if (!domain.Contains('.')) return await SendAsync(_rootServer, domain);

        var tld = domain[(domain.LastIndexOf('.') + 1)..];
        if (!KnownServers.TryGetValue(tld, out var server))
        {
            var info = await SendAsync(_rootServer, tld);
            if (FindField(info, "domain") is null)
                throw new InvalidOperationException($"O TLD \".{tld}\" não existe.");
            server = FindReferral(info);
        }

        if (server is null)
            return $"O TLD .{tld} não tem servidor WHOIS; dados obtidos via RDAP:\n\n" + await _rdapFallback(domain);

        // O DENIC (.de) só devolve os detalhes com esta opção.
        return await SendAsync(server, server == "whois.denic.de" ? "-T dn " + domain : domain);
    }

    private async Task<string> QueryIpAsync(string ip)
    {
        var server = _rootServer;
        var visited = new HashSet<string> { server };
        var response = await SendAsync(server, ip);
        for (var i = 0; i < MaxReferrals; i++)
        {
            if (FindReferral(response) is not { } next || !visited.Add(next)) break;
            response = await SendAsync(next, ip);
        }
        return response;
    }

    private async Task<string> SendAsync(string server, string query)
    {
        var (host, port) = SplitPort(server);
        using var cts = new CancellationTokenSource(_timeout);
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, port, cts.Token);
            using var stream = tcp.GetStream();
            await stream.WriteAsync(Encoding.ASCII.GetBytes(query + "\r\n"), cts.Token);

            // No WHOIS a resposta só termina quando o servidor fecha a conexão.
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, cts.Token);
            return Decode(ms.ToArray());
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"{host} não respondeu em {_timeout.TotalSeconds:0.#} s.");
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new IOException($"falha ao consultar {host}: {ex.Message}", ex);
        }
    }

    /// <summary>UTF-8 quando válido; senão Latin-1, usado por servidores como o registro.br.</summary>
    public static string Decode(byte[] data)
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(data); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(data); }
    }

    /// <summary>Servidor indicado na resposta, ou null se não houver um utilizável.</summary>
    public static string? FindReferral(string response)
    {
        var value = FindField(response, "refer") ?? FindField(response, "whois") ?? FindField(response, "ReferralServer");
        if (value is null) return null;
        if (value.StartsWith("whois://", StringComparison.OrdinalIgnoreCase)) value = value["whois://".Length..];
        // rwhois:// e https:// são outros protocolos.
        return value.Contains("://") ? null : value.TrimEnd('/').ToLowerInvariant();
    }

    private static string? FindField(string response, string name)
    {
        foreach (var line in response.Split('\n'))
        {
            var colon = line.IndexOf(':');
            if (colon < 0 || !line[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            var value = line[(colon + 1)..].Trim();
            if (value.Length > 0) return value;
        }
        return null;
    }

    private static (string Host, int Port) SplitPort(string server)
    {
        var colon = server.LastIndexOf(':');
        return colon > 0 && int.TryParse(server[(colon + 1)..], out var port)
            ? (server[..colon], port)
            : (server, 43);
    }
}
