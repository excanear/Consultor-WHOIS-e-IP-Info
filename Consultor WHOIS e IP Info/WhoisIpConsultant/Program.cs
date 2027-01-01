using System.Text;

// Sem isto os acentos saem trocados no console do Windows. Pode falhar quando
// não há console de verdade; nesse caso segue com a codificação padrão.
try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }

var ipInfo = new IpInfoClient();
var app = new App(new WhoisClient(ipInfo.GetDomainRdapAsync), ipInfo, new DnsHelper(), Console.Out, Console.Error);

return args.Length == 0
    ? await app.RunInteractiveAsync(Console.In)
    : await app.ExecuteAsync(args[0], string.Join(' ', args.Skip(1)));
