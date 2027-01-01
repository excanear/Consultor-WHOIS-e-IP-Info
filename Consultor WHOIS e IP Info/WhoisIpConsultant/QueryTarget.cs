using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

/// <summary>Domínio ou IP já validado, pronto para ser enviado aos servidores.</summary>
public record QueryTarget(string Value, IPAddress? Ip)
{
    private static readonly Regex HostName = new(@"\A[a-z0-9_-]{1,63}(\.[a-z0-9_-]{1,63})*\z");

    /// <summary>Aceita domínio, IP ou URL. Domínios com acento viram punycode.</summary>
    public static QueryTarget Parse(string input)
    {
        var text = input.Trim();
        if (text.Contains("://") && Uri.TryCreate(text, UriKind.Absolute, out var uri))
            text = uri.Host;
        text = text.Trim('[', ']').TrimEnd('/', '.');

        // IPAddress aceita formas curtas ("8" vira 0.0.0.8); exige os 4 octetos.
        if (IPAddress.TryParse(text, out var ip) &&
            (ip.AddressFamily == AddressFamily.InterNetworkV6 || text.Count(c => c == '.') == 3))
            return new QueryTarget(ip.ToString(), ip);

        try
        {
            var host = new IdnMapping().GetAscii(text).ToLowerInvariant();
            if (host.Length <= 253 && HostName.IsMatch(host)) return new QueryTarget(host, null);
        }
        catch (ArgumentException) { }
        throw new FormatException($"\"{input.Trim()}\" não é um domínio ou IP válido.");
    }
}
