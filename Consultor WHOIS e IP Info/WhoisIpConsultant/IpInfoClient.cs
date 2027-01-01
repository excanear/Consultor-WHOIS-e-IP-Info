using System.Net;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;

public class IpGeoInfo
{
    public string? status { get; set; }
    public string? message { get; set; }
    public string? country { get; set; }
    public string? regionName { get; set; }
    public string? city { get; set; }
    public string? isp { get; set; }
    public string? org { get; set; }
    public string? query { get; set; }
    public double? lat { get; set; }
    public double? lon { get; set; }
    public string? timezone { get; set; }
}

public class IpInfoClient
{
    // O encoder padrão escreveria "S\u00E3o Paulo".
    private static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly HttpClient _http;

    public IpInfoClient(HttpMessageHandler? handler = null)
    {
        _http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(15) };
        // Servidores RDAP (ex.: ARIN) respondem 403 a requisições sem
        // User-Agent. Define um UA e aceita RDAP/JSON.
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WhoisIpConsultant/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/rdap+json");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public async Task<string> GetGeoAsync(QueryTarget target)
    {
        var url = $"http://ip-api.com/json/{target.Value}?fields=status,message,country,regionName,city,isp,org,query,lat,lon,timezone";
        using var resp = await GetAsync(url, "ip-api.com");
        if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            throw new HttpRequestException("limite de consultas do ip-api.com atingido; aguarde um minuto.");
        EnsureSuccess(resp, "ip-api.com");

        var geo = await resp.Content.ReadFromJsonAsync<IpGeoInfo>();
        if (geo?.status != "success")
            throw new InvalidOperationException($"ip-api.com não localizou {target.Value}: " + geo?.message switch
            {
                "private range" => "é um IP de rede privada.",
                "reserved range" => "é um IP reservado.",
                "invalid query" => "consulta inválida.",
                var other => other ?? "resposta vazia."
            });
        return JsonSerializer.Serialize(geo, Pretty);
    }

    public Task<string> GetRdapAsync(QueryTarget target) =>
        target.Ip is null ? GetDomainRdapAsync(target.Value) : FetchRdapAsync("ip", target.Value);

    public Task<string> GetDomainRdapAsync(string domain) => FetchRdapAsync("domain", domain);

    private async Task<string> FetchRdapAsync(string kind, string value)
    {
        using var resp = await GetAsync($"https://rdap.org/{kind}/{value}", "rdap.org");
        if (resp.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidOperationException($"{value} não foi encontrado no RDAP (não registrado ou TLD sem RDAP).");
        EnsureSuccess(resp, "RDAP");

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return JsonSerializer.Serialize(doc.RootElement, Pretty);
    }

    private async Task<HttpResponseMessage> GetAsync(string url, string service)
    {
        try { return await _http.GetAsync(url); }
        catch (TaskCanceledException)
        {
            throw new TimeoutException($"{service} não respondeu em {_http.Timeout.TotalSeconds:0} s.");
        }
    }

    private static void EnsureSuccess(HttpResponseMessage resp, string service)
    {
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"{service} respondeu HTTP {(int)resp.StatusCode}.");
    }
}
