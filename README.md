# Consultor WHOIS e IP Info (C#)

[![CI](https://github.com/excanear/Consultor-WHOIS-e-IP-Info/actions/workflows/ci.yml/badge.svg)](https://github.com/excanear/Consultor-WHOIS-e-IP-Info/actions/workflows/ci.yml)

Ferramenta de linha de comando em .NET 8 para consultar WHOIS, geolocalização de IP, RDAP e DNS.

## Comandos

| Comando | O que faz |
|---|---|
| `whois <dominio ou ip>` | Dados de registro de um domínio, IPv4 ou IPv6 |
| `ip <endereco-ip>` | Geolocalização e provedor, via ip-api.com |
| `rdap <ip ou dominio>` | Dados de registro em JSON, via rdap.org |
| `dns <dominio>` | Registros A e MX |
| `dns <endereco-ip>` | DNS reverso (PTR) |
| `help` | Lista os comandos |

Também são aceitas URLs (`whois https://google.com/busca`) e domínios com acento.

## Como usar

### Baixar pronto (Windows)

Baixe o `WhoisIpConsultant.exe` na [página de releases](https://github.com/excanear/Consultor-WHOIS-e-IP-Info/releases/latest). Ele não precisa de instalação nem do .NET. Abra um terminal na pasta do arquivo e rode:

```powershell
.\WhoisIpConsultant.exe whois google.com
```

Com dois cliques, ele abre no modo interativo. O `.exe` não tem assinatura digital, então o Windows pode mostrar um aviso do SmartScreen.

### Compilar do código

Você precisa do [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) ou mais novo e do Git.

```powershell
git clone https://github.com/excanear/Consultor-WHOIS-e-IP-Info.git
cd "Consultor-WHOIS-e-IP-Info\Consultor WHOIS e IP Info\WhoisIpConsultant"
dotnet build
```

No Linux ou macOS, use `/` no lugar de `\` no caminho.

### Exemplos

```powershell
dotnet run -- whois google.com
dotnet run -- whois bbc.co.uk
dotnet run -- whois 8.8.8.8
dotnet run -- ip 1.1.1.1
dotnet run -- rdap 208.67.222.222
dotnet run -- rdap google.com
dotnet run -- dns microsoft.com
dotnet run -- dns 8.8.8.8
```

### Modo interativo

Rode sem argumentos e digite os comandos:

```
dotnet run

comando> whois example.com
comando> ip 8.8.8.8
comando> exit
```

### Uso em scripts

Os resultados vão para a saída padrão e os erros para a saída de erro. Códigos de saída:

| Código | Significado |
|---|---|
| 0 | A consulta foi respondida |
| 1 | A consulta falhou |
| 2 | Comando desconhecido ou sem argumento |

No `whois`, um domínio não registrado costuma sair com código 0: o servidor respondeu, e cada um escreve o "não encontrado" de um jeito.

## Como funciona

- **WHOIS de domínio:** `.com`, `.net`, `.org`, `.br` e `.io` vão direto ao servidor do registro. Para os outros TLDs, o programa pergunta à IANA qual é o servidor. Vários TLDs (`.dev`, `.app`, `.uk`) não têm mais servidor WHOIS listado; nesses casos os dados vêm do RDAP, em JSON.
- **WHOIS de IP:** começa na IANA e segue as indicações até o registro responsável (ARIN, RIPE, LACNIC etc.).
- **Limite de tempo:** 15 segundos por servidor WHOIS ou consulta HTTP.

## Limitações

- O ip-api.com é gratuito, tem limite de requisições e é consultado por HTTP, sem criptografia.
- A consulta WHOIS usa a porta 43, que algumas redes corporativas bloqueiam. O comando `rdap` usa HTTPS e serve de alternativa.
- Alguns TLDs não têm WHOIS nem RDAP públicos.

## Estrutura

Dentro de `Consultor WHOIS e IP Info/`:

- `WhoisIpConsultant/`
  - `Program.cs`: ponto de entrada
  - `App.cs`: comandos e modo interativo
  - `QueryTarget.cs`: validação do domínio ou IP digitado
  - `WhoisClient.cs`: cliente WHOIS
  - `IpInfoClient.cs`: geolocalização e RDAP
  - `DnsHelper.cs`: consultas A, MX e PTR
- `WhoisIpConsultant.Tests/`: testes automatizados, que não dependem da internet

Para rodar os testes, a partir de `Consultor WHOIS e IP Info/`:

```powershell
dotnet test
```

## Possíveis melhorias

- Cache local para consultas repetidas
- Interface gráfica
- Exportação para CSV
