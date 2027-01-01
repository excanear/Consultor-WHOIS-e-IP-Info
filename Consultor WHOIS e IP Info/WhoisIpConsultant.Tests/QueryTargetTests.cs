using Xunit;

public class QueryTargetTests
{
    [Theory]
    [InlineData(" Google.COM. ", "google.com", false)]
    [InlineData("https://google.com/busca?q=1", "google.com", false)]
    [InlineData("https://[2001:4860:4860::8888]/", "2001:4860:4860::8888", true)]
    [InlineData("8.8.8.8", "8.8.8.8", true)]
    [InlineData("8", "8", false)]
    [InlineData("ação.com.br", "xn--ao-siap.com.br", false)]
    public void Normaliza(string input, string expected, bool isIp)
    {
        var target = QueryTarget.Parse(input);
        Assert.Equal(expected, target.Value);
        Assert.Equal(isIp, target.Ip is not null);
    }

    [Theory]
    [InlineData("a b.com")]
    [InlineData("a.com\r\nb.com")]
    [InlineData("a..com")]
    [InlineData("a.com/../x")]
    [InlineData(".")]
    public void Recusa_entrada_invalida(string input) =>
        Assert.Throws<FormatException>(() => QueryTarget.Parse(input));
}
