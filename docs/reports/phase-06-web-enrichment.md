# Fase 6 — Web Enrichment determinístico

**Data:** 2026-08-12
**Escopo:** Buscar e extrair conteúdo textual de URLs externas (ex: links `lnkd.in`/ATS
encontrados em posts do LinkedIn) de forma determinística (HTTP + parsing HTML), com
proteção SSRF/DNS-rebinding robusta.
**Não implementado nesta fase:** IA, scoring, persistência, migrations, integração
automática com o discovery pipeline, Playwright.

---

## Packages

- **AngleSharp 1.7.1** (`JobFinder.Infrastructure`) — biblioteca de parsing HTML madura,
  ativamente mantida, licença MIT, sem dependências pesadas, compatível com .NET 10 sem
  ressalvas (`dotnet add package` resolveu automaticamente a versão estável mais recente,
  não uma pré-release). Escolhida em vez de HtmlAgilityPack por ter uma API de DOM mais
  moderna (`IDocument`/`IElement`/`INode`, `QuerySelectorAll` no estilo `document.querySelector`
  do browser) e por ser a opção mais recomendada atualmente para parsing HTML sem browser
  real em .NET.
- Nenhum outro pacote novo — `Microsoft.Extensions.Http` (para `IHttpClientFactory`) já
  estava referenciado pela Infrastructure desde fases anteriores.
- Nenhuma dependência de Playwright/Chromium foi adicionada, conforme instruído.

## Arquitetura

```text
Domain
└── WebEnrichmentResult.cs        — contrato de resultado (OriginalUrl, FinalUrl, WasRedirected,
                                     FetchSucceeded, FailureReason, HttpStatusCode, ContentType,
                                     IsHtml, Title, TextContent)

Application/WebEnrichment
└── IWebEnrichmentService.cs      — EnrichAsync(Uri, CancellationToken) — a Application não conhece
                                     HttpClient/redirects/headers/parser HTML/detalhes de scraping.

Infrastructure/WebEnrichment
├── WebEnrichmentOptions.cs        — TimeoutSeconds, MaxRedirects, MaxContentBytes, MaxTextCharacters, UserAgent
├── IHostAddressResolver.cs        — abstração de DNS (+ DnsHostAddressResolver real), testável sem rede
├── IpAddressGuard.cs              — função pura: IP está em faixa privada/loopback/link-local/reservada?
├── SsrfBlockedException.cs        — sinaliza bloqueio SSRF através da pilha do HttpClient
├── SsrfProtectedConnect.cs        — ConnectCallback do SocketsHttpHandler; expõe ValidateAsync testável isoladamente
├── IHtmlContentExtractor.cs / AngleSharpHtmlContentExtractor.cs — título + texto via AngleSharp
├── TextNormalization.cs           — whitespace + truncamento (compartilhado por HTML e text/plain)
└── WebEnrichmentService.cs        — orquestra: validação de esquema, loop manual de redirect,
                                      leitura limitada do corpo, content-type, extração
```

`WebEnrichmentService` é registrado via `AddWebEnrichment(configuration)` em
`JobFinder.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs` — não integrado
ao `Program.cs`/discovery pipeline (fora de escopo desta fase, conforme instruído).

## Fluxo

```text
validar esquema (http/https)
  ↓
[loop, até MaxRedirects]
  validar esquema do hop atual
  ↓
  enviar GET via HttpClient nomeado "WebEnrichment"
  (SocketsHttpHandler, AllowAutoRedirect=false, ConnectCallback com proteção SSRF)
  ↓
  3xx com Location? → resolver (absoluto ou relativo) → validar de novo → repetir loop
  ↓ (resposta final, não-redirect)
  status fora de 2xx? → falha estruturada com HttpStatusCode
  ↓
  Content-Length conhecido e > limite? → falha estruturada, corpo nem é baixado
  ↓
  Content-Type não é text/html nem text/plain? → FetchSucceeded=true, IsHtml=false, TextContent=null
  ↓
  ler corpo (stream, parar em MaxContentBytes mesmo sem Content-Length)
  ↓
  text/html → AngleSharp: remover script/style/noscript/svg → título + texto com quebras de bloco → normalizar → truncar
  text/plain → normalizar → truncar
  ↓
  WebEnrichmentResult
```

## SSRF

**Hostname literal bloqueado:** `localhost` (case-insensitive), verificado antes de
qualquer resolução DNS.

**Faixas de IP bloqueadas** (`IpAddressGuard`, função pura testada isoladamente):
- IPv4: `0.0.0.0/8`, `10.0.0.0/8`, `127.0.0.0/8` (loopback), `169.254.0.0/16` (link-local,
  inclui o endpoint de metadata de nuvem `169.254.169.254`), `172.16.0.0/12`, `192.168.0.0/16`.
- IPv6: `::1` (loopback), `fc00::/7` (unique-local), `fe80::/10` (link-local).
- Endereços IPv4 mapeados em IPv6 (`::ffff:127.0.0.1` etc.) são desembrulhados
  (`IPAddress.MapToIPv4()`) antes da checagem, para que essa forma não seja um bypass.
- Família de endereço desconhecida (nem IPv4 nem IPv6): bloqueada por padrão (fail-safe).

**Validação de redirect:** como os redirecionamentos são resolvidos **manualmente**
(`AllowAutoRedirect=false`), cada novo hop passa pelo mesmo `HttpClient`/`SocketsHttpHandler`
guardado — ou seja, cada hop é validado antes de qualquer conexão, incluindo o caso
`https://public.example → 302 Location: http://127.0.0.1/admin` (bloqueado antes de qualquer
tentativa de conexão ao destino privado).

**Proteção contra DNS rebinding:** a validação acontece dentro do
`SocketsHttpHandler.ConnectCallback` (`SsrfProtectedConnect`), no momento exato da conexão
TCP — o host é resolvido via `IHostAddressResolver`, **todos** os IPs resolvidos são
verificados (não só o primeiro), e se nenhum estiver bloqueado, a conexão TCP é feita
**diretamente para o mesmo IP validado** (nunca há uma segunda resolução DNS depois da
validação). Isso fecha completamente a janela clássica de DNS rebinding (resolver → validar
→ *reresolver e conectar*, onde uma segunda resposta DNS maliciosa poderia apontar para um
IP diferente).

## Redirects

- **Manual**, não pelo `HttpClientHandler` — necessário para validar SSRF em cada hop.
- Limite configurável (`MaxRedirects`, padrão 10); excedido → falha estruturada
  (`FetchSucceeded=false`, `FailureReason` menciona o limite). Loops (`A → B → A`) são
  detectados pelo mesmo contador — sem necessidade de rastrear URLs visitadas.
- `Location` relativo é resolvido corretamente contra a URL atual (`new Uri(currentUrl, location)`).
- Aceita os 5 status de redirect: 301, 302, 303, 307, 308.
- Redirect sem header `Location` → falha estruturada explícita.

## Limites

| Limite | Padrão | Comportamento ao exceder |
|---|---|---|
| `TimeoutSeconds` | 15 | Cobre a soma de **todos** os hops de redirect + leitura do corpo. `OperationCanceledException` interno vira falha estruturada; cancelamento externo genuíno nunca é convertido. |
| `MaxRedirects` | 10 | Falha estruturada, `FailureReason` explícito. |
| `MaxContentBytes` | 2.000.000 (2 MB) | Se `Content-Length` conhecido e maior: corpo nem é baixado (falha estruturada). Se desconhecido: leitura para exatamente no limite (nunca aloca o corpo inteiro) e o texto capturado até ali é processado best-effort. |
| `MaxTextCharacters` | 50.000 | Truncamento determinístico, seguro para pares substitutos UTF-16 (nunca corta no meio de um emoji/caractere composto). |

## HTML extraction

- Biblioteca: AngleSharp 1.7.1.
- Tags removidas por completo: `script`, `style`, `noscript`, `svg`.
- `nav`/`footer`/`header` **não** são removidos (decisão deliberada — risco de remover
  conteúdo real de vaga colocado nesses elementos por engano seria pior que preservá-los).
- Elementos de bloco (`p`, `div`, `h1`-`h6`, `li`, `table`, `tr`, `section`, `article`, `ul`,
  `ol`, `header`, `footer`, `nav`, `blockquote`, `pre`, `br`) recebem uma quebra de linha ao
  redor durante a extração, para que HTML minificado (sem espaço entre tags) não produza
  texto colado (ex: "SeniorDeveloperRequirements").
- Whitespace normalizado depois da extração (`TextNormalization`, nunca durante o parsing
  HTML em si): runs de espaço/tab viram um único espaço; runs contendo quebra de linha viram
  uma única quebra de linha (preserva separação de parágrafos).
- `Title`: `IDocument.Title` (já resolve `<title>`), normalizado; `null` quando ausente.
- **Meta description e canonical URL não foram implementados** — avaliados como opcionais
  pelo prompt de trabalho e descartados para manter o contrato mínimo e o escopo enxuto.

## Failure model

| Cenário | `FetchSucceeded` | Observação |
|---|---|---|
| Esquema não suportado (`file:`, `ftp:`, `javascript:`) | `false` | Nenhuma requisição de rede é feita. |
| Bloqueio SSRF (hostname/IP/redirect) | `false` | `FailureReason` menciona "SSRF". |
| Timeout | `false` | `FailureReason` menciona o timeout configurado. |
| 403 / 404 / 429 / 500 (ou qualquer status fora de 2xx) | `false` | `HttpStatusCode` sempre registrado; corpo não é lido para status de erro. |
| Redirect sem `Location` | `false` | `FailureReason` explícito. |
| Loop/limite de redirecionamentos excedido | `false` | `FailureReason` menciona o limite. |
| `Content-Length` > limite | `false` | Corpo nem é baixado. |
| Conteúdo não-HTML/não-texto (ex: PDF) | `true` | `IsHtml=false`, `TextContent=null` — não é tratado como erro, apenas não processado. |
| 2xx com HTML/texto válido | `true` | `Title`/`TextContent` preenchidos quando aplicável. |
| Cancelamento externo | *(exceção)* | `OperationCanceledException` propagada — nunca convertida em resultado estruturado. |

## Testes

- **Baseline confirmado antes de qualquer mudança:** 245/245 passando.
- **Novos testes adicionados:** 76, distribuídos em:
  - `IpAddressGuardTests` — todas as faixas IPv4/IPv6 bloqueadas e permitidas da seção 37,
    incluindo desembrulho de IPv4-mapeado-em-IPv6.
  - `SsrfProtectedConnectTests` — `ValidateAsync` isolado (sem HttpClient/rede real): host
    público permitido, `localhost` bloqueado, IPs privados literais bloqueados, DNS
    rebinding (host resolvendo para IP privado, e para uma mistura de IP público+privado),
    host sem resolução.
  - `TextNormalizationTests` — colapso de espaços/quebras, truncamento seguro para
    surrogate pairs.
  - `AngleSharpHtmlContentExtractorTests` — título, remoção de script/style/noscript/svg,
    normalização de whitespace sem colar palavras, truncamento, corpo vazio.
  - `WebEnrichmentServiceTests` — esquemas bloqueados sem request, sucesso HTML simples,
    cadeia de redirect, redirect relativo, loop de redirect, redirect sem Location, status
    codes 403/404/429/500, content-type não suportado, text/plain, Content-Length excedido,
    stream sem Content-Length parando no limite, truncamento de texto, cancelamento externo,
    argumento nulo, e **dois testes SSRF end-to-end através do pipeline real de conexão**
    (`SocketsHttpHandler` + `ConnectCallback` real, sem rede real — a exceção é lançada antes
    de qualquer tentativa de conexão).
- **Total:** 245 + 76 = **321/321 passando** (`dotnet test`).

## Smoke real

Executado contra URLs públicas reais (harness descartado após uso, não versionado):

| Caso | URL | Status | Redirect | Content-Type | Título | Tamanho texto | Duração |
|---|---|---|---|---|---|---|---|
| 1 — HTML público simples | `https://example.com/` | 200 | Não | `text/html` | "Example Domain" | 127 | 297ms |
| 2 — Redirect público conhecido | `https://httpbin.org/redirect/2` | 200 (final) | Sim → `https://httpbin.org/get` | `application/json` | — | 0 (JSON não é HTML/plain) | 1005ms |
| 3 — SSRF (deve ser bloqueado) | `http://127.0.0.1:65535/` | — | Não | — | — | — | 7ms (bloqueado antes de qualquer conexão) |

O caso 2 confirma que redirecionamentos (inclusive múltiplos, `redirect/2`) são seguidos
corretamente e o `FinalUrl` reflete o destino real; como o destino final devolve
`application/json` (não HTML/texto), o serviço corretamente não tentou extrair texto dele
(`FetchSucceeded=true`, `IsHtml=false`) — comportamento esperado, não uma falha.

**Sobre o link `lnkd.in` dos fixtures:** `docs/linkedin-mcp/search-posts-example.json`
contém `https://lnkd.in/AbCdEfGh`, mas esse valor é claramente um placeholder sanitizado
(não um link real) — usá-lo não testaria nada real. Conforme instruído ("se não houver uma
URL real válida, não invente uma"), esse caso foi **omitido** do smoke real.

## Casos candidatos a Playwright

**Nenhum encontrado.** Todos os 3 casos do smoke real (incluindo um redirect encadeado)
foram resolvidos com sucesso via `HttpClient` simples. Nenhum 403/anti-bot foi observado nos
testes reais desta fase.

## Build final

```text
dotnet restore   → OK
dotnet build --no-restore   → 0 Aviso(s) / 0 Erro(s)
dotnet test --no-build      → 321/321 aprovados
```

## Dívida técnica / limitações reais restantes

- Nenhum teste real foi feito contra um ATS real (Greenhouse/Lever/Gupy/Workday) — o smoke
  usou apenas infraestrutura pública genérica (`example.com`, `httpbin.org`), pois nenhuma
  URL real e válida de ATS estava disponível nos fixtures sanitizados do projeto.
- `nav`/`footer`/`header` não são removidos do texto extraído — para páginas com menus de
  navegação extensos, o texto pode incluir ruído não relacionado à vaga em si. Decisão
  deliberada (evitar remover conteúdo real por engano), mas é uma limitação real conhecida.
- Extração de HTML não implementa "readability" (não distingue o "conteúdo principal" de
  barras laterais/blocos relacionados) — aceito conforme instruído ("não precisa
  implementar readability perfeita").
- `MetaDescription` e `CanonicalUrl` não foram implementados (avaliados como opcionais e
  descartados para manter o contrato mínimo).
- Sem retry automático (mesmo para falhas transitórias de conexão) — decisão deliberada
  conforme instruído, para não introduzir uma dependência como Polly nesta fase.
- Serviço não integrado ao discovery pipeline nem persistido — fora de escopo desta fase.
