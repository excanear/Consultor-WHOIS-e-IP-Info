using System.Net;
using DnsClient;

public class DnsHelper
{
    private readonly LookupClient _lookup = new();

    public async Task<IReadOnlyCollection<string>> GetARecordsAsync(string name)
    {
        var res = Check(await _lookup.QueryAsync(name, QueryType.A), name);
        return res.Answers.ARecords().Select(r => r.Address.ToString()).ToList();
    }

    public async Task<IReadOnlyCollection<string>> GetMxRecordsAsync(string name)
    {
        var res = Check(await _lookup.QueryAsync(name, QueryType.MX), name);
        return res.Answers.MxRecords().OrderBy(r => r.Preference)
            .Select(r => $"{r.Exchange.Value} (priority {r.Preference})").ToList();
    }

    public async Task<IReadOnlyCollection<string>> ReverseLookupAsync(IPAddress ip)
    {
        var res = await _lookup.QueryReverseAsync(ip);
        // Para um IP, "não existe" só significa que ninguém cadastrou o PTR.
        if (res.Header.ResponseCode != DnsHeaderResponseCode.NotExistentDomain) Check(res, ip.ToString());
        return res.Answers.PtrRecords().Select(r => r.PtrDomainName.Value).ToList();
    }

    private static IDnsQueryResponse Check(IDnsQueryResponse res, string name)
    {
        if (res.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain)
            throw new InvalidOperationException($"o domínio {name} não existe no DNS.");
        if (res.HasError)
            throw new InvalidOperationException($"falha na consulta DNS de {name}: {res.ErrorMessage}");
        return res;
    }
}
