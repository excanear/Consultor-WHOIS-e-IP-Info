using System.Net;

/// <summary>Interpreta os comandos. Dados vão para output; erros, para error.</summary>
public class App
{
    public const int Ok = 0;
    public const int Failure = 1;
    public const int UsageError = 2;

    private const string Help =
        "Consultor WHOIS e IP Info - uso:\n" +
        "  whois <dominio ou ip>   dados de registro\n" +
        "  ip <endereco-ip>        geolocalização\n" +
        "  rdap <ip ou dominio>    dados de registro em JSON\n" +
        "  dns <dominio>           registros A e MX\n" +
        "  dns <endereco-ip>       DNS reverso (PTR)\n" +
        "  help                    esta ajuda\n" +
        "  exit                    sai do modo interativo";

    private readonly WhoisClient _whois;
    private readonly IpInfoClient _ipInfo;
    private readonly DnsHelper _dns;
    private readonly TextWriter _out;
    private readonly TextWriter _err;

    public App(WhoisClient whois, IpInfoClient ipInfo, DnsHelper dns, TextWriter output, TextWriter error)
    {
        _whois = whois;
        _ipInfo = ipInfo;
        _dns = dns;
        _out = output;
        _err = error;
    }

    public async Task<int> RunInteractiveAsync(TextReader input)
    {
        _out.WriteLine(Help);
        while (true)
        {
            _out.Write("\ncomando> ");
            var line = await input.ReadLineAsync();
            if (line is null) return Ok; // fim da entrada (Ctrl+Z ou pipe)

            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            if (parts[0].Equals("exit", StringComparison.OrdinalIgnoreCase)) return Ok;
            await ExecuteAsync(parts[0], parts.Length > 1 ? parts[1] : "");
        }
    }

    public async Task<int> ExecuteAsync(string command, string argument)
    {
        command = command.ToLowerInvariant();
        if (command is "help" or "--help" or "-h" or "/?")
        {
            _out.WriteLine(Help);
            return Ok;
        }
        if (command is not ("whois" or "ip" or "rdap" or "dns"))
        {
            _err.WriteLine($"Comando desconhecido: {command}\n\n{Help}");
            return UsageError;
        }
        if (string.IsNullOrWhiteSpace(argument))
        {
            _err.WriteLine($"Use: {command} {(command == "ip" ? "<endereco-ip>" : "<dominio ou ip>")}");
            return UsageError;
        }

        try
        {
            var target = QueryTarget.Parse(argument);
            _out.WriteLine(command switch
            {
                "whois" => await _whois.QueryAsync(target),
                "ip" => await _ipInfo.GetGeoAsync(target),
                "rdap" => await _ipInfo.GetRdapAsync(target),
                _ => await QueryDnsAsync(target),
            });
            return Ok;
        }
        catch (Exception ex)
        {
            _err.WriteLine("Erro: " + ex.Message);
            return Failure;
        }
    }

    private async Task<string> QueryDnsAsync(QueryTarget target)
    {
        if (target.Ip is IPAddress ip)
            return Section("PTR records", await _dns.ReverseLookupAsync(ip));

        var a = await _dns.GetARecordsAsync(target.Value);
        var mx = await _dns.GetMxRecordsAsync(target.Value);
        return Section("A records", a) + "\n\n" + Section("MX records", mx);
    }

    private static string Section(string title, IReadOnlyCollection<string> records) =>
        $"{title}:\n" + (records.Count == 0 ? "(nenhum)" : string.Join('\n', records));
}
