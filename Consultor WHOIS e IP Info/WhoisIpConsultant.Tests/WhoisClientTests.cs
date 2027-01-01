using System.Text;
using Xunit;

public class WhoisClientTests
{
    private static Task<string> NoRdap(string d) => throw new InvalidOperationException("RDAP não esperado: " + d);

    private static Task<string> Query(FakeWhoisServer root, string target, Func<string, Task<string>>? rdap = null, TimeSpan? timeout = null) =>
        new WhoisClient(rdap ?? NoRdap, root.Address, timeout).QueryAsync(QueryTarget.Parse(target));

    [Fact]
    public async Task Le_a_resposta_inteira_mesmo_com_pausa_no_meio()
    {
        using var server = new FakeWhoisServer(async (_, s) =>
        {
            await s.WriteAsync(Encoding.UTF8.GetBytes("aviso legal\n"));
            await Task.Delay(300);
            await s.WriteAsync(Encoding.UTF8.GetBytes("NetRange: 8.8.8.0 - 8.8.8.255\n"));
        });
        Assert.Contains("NetRange", await Query(server, "8.8.8.8"));
    }

    [Fact]
    public async Task Servidor_mudo_gera_timeout()
    {
        using var server = new FakeWhoisServer((_, _) => Task.Delay(5000));
        await Assert.ThrowsAsync<TimeoutException>(() => Query(server, "8.8.8.8", timeout: TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Tld_desconhecido_segue_o_servidor_indicado_pela_iana()
    {
        using var registry = new FakeWhoisServer(q => $"registro de {q}");
        using var root = new FakeWhoisServer(_ => $"domain: EXEMPLO\nwhois: {registry.Address}\n");
        Assert.Equal("registro de site.exemplo", await Query(root, "site.exemplo"));
        Assert.Equal(new[] { "exemplo" }, root.Queries);
    }

    [Fact]
    public async Task Tld_sem_whois_usa_rdap()
    {
        using var root = new FakeWhoisServer(_ => "refer:        \n\ndomain: DEV\nwhois:        \n");
        var result = await Query(root, "nic.dev", d => Task.FromResult("rdap de " + d));
        Assert.Contains("não tem servidor WHOIS", result);
        Assert.Contains("rdap de nic.dev", result);
    }

    [Fact]
    public async Task Tld_inexistente_e_erro()
    {
        using var root = new FakeWhoisServer(_ => "% This query returned 0 objects.\n");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Query(root, "a.naoexiste"));
    }

    [Theory]
    [InlineData("193.0.6.139")]
    [InlineData("2001:4860:4860::8888")]
    public async Task Ip_segue_as_indicacoes_ate_o_registro_final(string ip)
    {
        using var final = new FakeWhoisServer(q => "dono de " + q);
        using var middle = new FakeWhoisServer(_ => $"ReferralServer:  whois://{final.Address}\n");
        using var root = new FakeWhoisServer(_ => $"refer: {middle.Address}\n");
        Assert.Equal("dono de " + ip, await Query(root, ip));
    }

    [Fact]
    public async Task Indicacao_circular_nao_entra_em_loop()
    {
        FakeWhoisServer? server = null;
        using (server = new FakeWhoisServer(_ => $"refer: {server!.Address}\n"))
        {
            await Query(server, "8.8.8.8");
            Assert.Single(server.Queries);
        }
    }

    [Fact]
    public void Decodifica_utf8_e_latin1()
    {
        Assert.Equal("Núcleo", WhoisClient.Decode(Encoding.UTF8.GetBytes("Núcleo")));
        Assert.Equal("Núcleo", WhoisClient.Decode(Encoding.Latin1.GetBytes("Núcleo")));
    }

    [Theory]
    [InlineData("ReferralServer: rwhois://rwhois.exemplo.net:4321")]
    [InlineData("nada aqui")]
    public void Ignora_indicacao_que_nao_e_whois(string response) => Assert.Null(WhoisClient.FindReferral(response));
}
