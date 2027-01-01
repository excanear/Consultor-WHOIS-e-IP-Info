using System.Net;
using System.Text;
using Xunit;

public class AppTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _code;
        private readonly string _body;
        public string? Url;
        public StubHandler(HttpStatusCode code, string body) { _code = code; _body = body; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage(_code) { Content = new StringContent(_body, Encoding.UTF8, "application/json") });
        }
    }

    private readonly StringWriter _out = new();
    private readonly StringWriter _err = new();

    private App Create(HttpMessageHandler? handler = null)
    {
        var ip = new IpInfoClient(handler ?? new StubHandler(HttpStatusCode.OK, "{}"));
        return new App(new WhoisClient(ip.GetDomainRdapAsync), ip, new DnsHelper(), _out, _err);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("EXIT\nfoo\n")]
    public async Task Interativo_termina_no_fim_da_entrada_ou_no_exit(string input)
    {
        var run = Create().RunInteractiveAsync(new StringReader(input));
        Assert.Equal(App.Ok, await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("", _err.ToString());
    }

    [Theory]
    [InlineData("foo", "x", App.UsageError)]
    [InlineData("whois", "", App.UsageError)]
    [InlineData("whois", "dominio invalido", App.Failure)]
    [InlineData("help", "", App.Ok)]
    public async Task Codigos_de_saida(string cmd, string arg, int expected) =>
        Assert.Equal(expected, await Create().ExecuteAsync(cmd, arg));

    [Fact]
    public async Task Ip_mostra_acentos()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{\"status\":\"success\",\"city\":\"São Paulo\"}");
        Assert.Equal(App.Ok, await Create(handler).ExecuteAsync("ip", "200.160.2.3"));
        Assert.Contains("São Paulo", _out.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{\"status\":\"fail\",\"message\":\"private range\"}", "rede privada")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "limite")]
    public async Task Ip_com_falha_devolve_erro(HttpStatusCode code, string body, string expected)
    {
        Assert.Equal(App.Failure, await Create(new StubHandler(code, body)).ExecuteAsync("ip", "192.168.0.1"));
        Assert.Contains(expected, _err.ToString());
        Assert.Equal("", _out.ToString());
    }

    [Theory]
    [InlineData("8.8.8.8", "https://rdap.org/ip/8.8.8.8")]
    [InlineData("google.com", "https://rdap.org/domain/google.com")]
    public async Task Rdap_escolhe_o_endereco_certo(string target, string url)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        Assert.Equal(App.Ok, await Create(handler).ExecuteAsync("rdap", target));
        Assert.Equal(url, handler.Url);
    }

    [Fact]
    public async Task Rdap_nao_encontrado_devolve_erro() =>
        Assert.Equal(App.Failure, await Create(new StubHandler(HttpStatusCode.NotFound, "")).ExecuteAsync("rdap", "x.dev"));
}
