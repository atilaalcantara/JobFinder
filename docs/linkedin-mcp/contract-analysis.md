# LinkedIn MCP — Análise de Contrato Real (Spike Técnico)

> **Data do spike:** 2026-08-12
> **MCP:** [stickerdaniel/linkedin-mcp-server](https://github.com/stickerdaniel/linkedin-mcp-server) (comunitário, não oficial do LinkedIn)
> **Ambiente:** container Docker `linkedin-mcp` (imagem `stickerdaniel/linkedin-mcp-server:latest`), Streamable HTTP em `http://127.0.0.1:8080/mcp`, sessão autenticada e persistida em `~/.linkedin-mcp`.
> **Método:** runtime discovery via MCP Inspector CLI (`npx @modelcontextprotocol/inspector@latest --cli`), chamadas reais de baixo volume, sem ações destrutivas/sociais.
>
> Este documento descreve **apenas o que foi observado ou está oficialmente documentado no README do projeto**. Nenhum campo foi inferido sem evidência.

---

## 1. Tools relevantes

Das 19 tools expostas pelo servidor, estas são relevantes para o objetivo (buscar vagas .NET/C# Pleno, remoto, BR/internacional, a partir de posts + LinkedIn Jobs):

| Tool | Read/Write | Relevância | Testada neste spike |
|---|---|---|---|
| `search_posts` | Read | ⭐⭐⭐ Alta — fonte 1 (posts de recrutadores) | ✅ Sim (2 chamadas) |
| `search_jobs` | Read | ⭐⭐⭐ Alta — fonte 2 (LinkedIn Jobs) | ✅ Sim |
| `get_job_details` | Read | ⭐⭐⭐ Alta — enriquecimento de vaga | ✅ Sim |
| `get_person_profile` | Read | ⭐⭐ Média — dados do recrutador/autor | ✅ Sim (1 chamada) |
| `get_saved_jobs` | Read | ⭐ Baixa/Média — não usado agora | ❌ Não |
| `get_company_profile` | Read | ⭐ Baixa/Média — contexto de empresa | ❌ Não |
| `get_my_profile` | Read | Baixa | ❌ Não |
| `search_people`, `get_company_posts`, `search_companies`, `get_company_employees`, `get_sidebar_profiles`, `get_feed` | Read | Baixa (fora do escopo atual) | ❌ Não |
| `get_inbox`, `get_conversation`, `search_conversations` | Read* | Não relevante ao objetivo | ❌ Não |
| `connect_with_person`, `send_message` | **Write/destrutivo** | ⚠️ Fora do escopo — NUNCA usar sem confirmação explícita do usuário | ❌ Não (propositalmente) |
| `close_session` | Write (utilitário) | Não relevante ao domínio | ❌ Não |

Schemas completos de entrada: ver [tools.json](tools.json) e [tools.md](tools.md) (gerados via `tools/list` real).

**Achado importante:** o `outputSchema` declarado pelo servidor MCP é **genérico** para todas as 19 tools (`{"type":"object","additionalProperties":true}`). Ou seja, **o formato de saída não é tipado pelo protocolo MCP** — só foi possível descobrir o formato real chamando as tools e inspecionando o payload (o que este spike fez).

---

## 2. Search Posts (`search_posts`)

**Parâmetros de entrada:** `keywords` (obrigatório), `date_posted` (`past-24h`/`past-week`/`past-month`, também aceita os spellings de `search_jobs`), `max_pages` (1–10, default 3, = profundidade de scroll, não paginação real de API).

**Formato de retorno real** (ver [search-posts-example.json](search-posts-example.json)):

```
{ "url": string, "sections": { "search_results": string }, "job_ids": null|array, "references": { "search_results": [ {kind, url, text, context} ] } }
```

### Campos confirmados

| Campo pedido | Disponível? | Como |
|---|---|---|
| Texto completo da publicação | ✅ SIM | Embutido em `sections.search_results` (texto bruto concatenado de todos os posts da página) |
| Autor (nome) | ✅ SIM | Embutido no texto, e o nome também aparece em `references[].text` quando `kind=person` |
| Headline/cargo do autor | ✅ SIM (parcial) | Embutido no texto logo após o nome (ex: "Business Manager at X") — **não é um campo separado**, precisa parsing de texto |
| URL do perfil do autor | ✅ SIM | `references[].url` quando `kind=person` (formato `/in/{username}/`) |
| URL da publicação (permalink do post) | ❌ **NÃO DISPONÍVEL** | Nenhuma referência do tipo "post"/"activity" com URN foi observada. Não existe identificador único de post exposto pela tool. |
| Timestamp/data | ⚠️ PARCIAL | Apenas string relativa e imprecisa (`"9 h"`, `"1 d"`, `"3 sem"`), embutida no texto. **Sem data ISO/absoluta.** Não é confiável para ordenar com precisão nem para dedup por data exata. |
| Empresa mencionada | ✅ SIM (quando o post referencia uma vaga formal) | Aparece no card de vaga embutido no texto + `references[].url` quando `kind=company` |
| Links contidos no post | ⚠️ PARCIAL | Links **internos** do LinkedIn (pessoa/empresa/vaga) aparecem em `references[]`. Links **externos** (ex.: `lnkd.in/...`, `t.me/...`, sites de empresas) aparecem **somente como texto cru** dentro de `sections.search_results` — não são extraídos como campo estruturado. |
| Possível link de candidatura | ⚠️ PARCIAL/DERIVÁVEL | Quando presente, é um link `lnkd.in` (encurtado) embutido no texto livre do post. Precisa de HTTP fetch para resolver o destino real. Em outro caso observado, o "apply" era literalmente um e-mail em texto livre. |
| Identificador do post | ❌ **NÃO DISPONÍVEL** | Nenhum ID de post/activity é retornado. |
| Quantidade/estrutura de resultados | ⚠️ PARCIAL | Não há contador estruturado; o número de posts por chamada varia com `max_pages` (cada "página" ≈ 5 scrolls). Nos testes, 1 página retornou 3 posts. |
| Paginação/cursor | ❌ **NÃO DISPONÍVEL** | Não há cursor. É scroll infinito controlado só por `max_pages` — não é possível retomar de onde parou de forma determinística. |
| Metadata útil adicional | ✅ SIM | Contadores de engajamento (reações/comentários/compartilhamentos) embutidos como texto solto; badge "Vaga verificada"; card de vaga formal embutido quando existe. |

### Limitações principais
- **Tudo é texto scraped, não JSON estruturado por post.** A aplicação .NET precisará implementar um parser de texto (regex/heurísticas) para segmentar posts individuais dentro da string `sections.search_results`.
- `references[]` não indica de qual post específico cada referência veio (correlação apenas por ordem de aparição, não garantida pelo schema).
- Sem data absoluta, sem ID de post, sem cursor — **desafio real para rodar diariamente sem duplicar resultados** (ver seção 6).

---

## 3. Search Jobs (`search_jobs`)

**Parâmetros de entrada:** `keywords` (obrigatório), `location`, `max_pages` (1–10, default 3), `date_posted` (`past_hour`/`past_24_hours`/`past_week`/`past_month`), `job_type` (enum múltiplo), `experience_level` (enum múltiplo, inclui `mid_senior` = nosso alvo "Pleno"), `work_type` (`on_site`/`remote`/`hybrid`), `easy_apply` (bool), `sort_by` (`date`/`relevance`).

**Formato de retorno real** (ver [search-jobs-example.json](search-jobs-example.json)): mesma forma de `search_posts` — `url`, `sections.search_results` (texto bruto), `job_ids` (array, **não confiável**, ver abaixo), `references.search_results[]`.

### Campos confirmados

| Campo pedido | Disponível? | Como |
|---|---|---|
| Job ID | ✅ SIM (com ressalva) | Extraível via regex de `references[].url` (`/jobs/view/{id}/`). O campo top-level `job_ids` existe mas **foi observado vazio (`[]`) mesmo com vagas presentes** — não confiar nele isoladamente. |
| Title | ✅ SIM | Embutido no texto (duplicado no card) |
| Company | ✅ SIM | Embutido no texto + `references[].url` quando `kind=company` |
| Location | ✅ SIM | Embutido no texto, junto com a modalidade entre parênteses |
| URL da vaga | ✅ SIM | `references[].url` no formato `/jobs/view/{id}/`, ou construível a partir do job_id |
| Modalidade (remoto/híbrido/presencial) | ✅ SIM | Texto solto entre parênteses após localização (ex: "(Remoto)") — não é enum estruturado, é texto livre |
| Data | ⚠️ PARCIAL | Só relativa (`"há 1 semana"`), sem ISO |
| Applicant count | ⚠️ PARCIAL | Proxy textual (ex: "Mais de 100 candidaturas") quando presente; não é sempre exibido |
| Easy apply | ✅ SIM (indireto) | Texto "Candidatura simplificada" aparece quando aplicável; correlaciona com o filtro `easy_apply` mas só como string, não bool estruturado |
| Descrição | ❌ **NÃO em search_jobs** | A busca retorna só o card resumido. Descrição completa exige `get_job_details` |
| Senioridade | ⚠️ DERIVÁVEL | Não é campo estruturado; costuma aparecer abreviada no título (ex: "PL" = Pleno, "JR", "SR") — requer heurística de parsing do título |
| Link externo / Apply URL | ❌ **NÃO DISPONÍVEL** em `search_jobs` | Resultados de busca não expõem nenhum link de candidatura, interno ou externo |
| Salário | ⚠️ PARCIAL | Aparece como texto livre **somente quando o anunciante optou por publicá-lo** (confirmado em 1 vaga real: "R$ 16K/month - R$ 22K/month"). Não é campo garantido. |

### Limitações principais
- Assim como `search_posts`, é texto scraped, não uma lista JSON de objetos vaga.
- `job_ids` no nível superior **não é confiável** — sempre validar via `references[]` também.
- Não há descrição completa nem apply URL — **`get_job_details` é obrigatório** para qualquer vaga que se queira avaliar de verdade.

---

## 4. Job Details (`get_job_details`)

**Parâmetro de entrada:** `job_id` (obrigatório, **string** — enviar como inteiro quebra a validação Pydantic).

**Formato de retorno real** (ver [job-details-example.json](job-details-example.json)): `url`, `sections.job_posting` (texto bruto único, bem mais completo), `references.job_posting[]` (poucas entradas — só empresa e self-link da vaga).

### Campos confirmados

| Campo pedido | Disponível? | Como |
|---|---|---|
| Descrição completa | ✅ SIM | Texto corrido completo em `sections.job_posting` |
| Requirements / Qualifications / Responsibilities | ⚠️ PARCIAL | Presentes como **seções dentro do texto livre** (títulos como "Responsabilidades e atribuições", "Requisitos e qualificações") SE o anunciante os usou — não são campos JSON separados |
| Company | ✅ SIM | Nome em texto + `references[]` com `kind=company` (sem URN aqui; URN só via `get_company_profile`) |
| Recruiter/hiring team | ⚠️ DERIVÁVEL/parcial | Em algumas vagas (não nesta específica) aparece um card "Conheça a equipe de contratação" com nome de uma pessoa — mas **sem link de contato direto além do link do perfil** |
| URLs | ⚠️ PARCIAL | Só self-link da vaga e link da empresa. **Nenhuma URL de apply/externa** |
| Apply URL | ❌ **NÃO DISPONÍVEL** | O botão "Candidatar-se" não é clicado nem seu destino (href) é capturado pela tool |
| External application URL | ❌ **NÃO DISPONÍVEL** | Mesmo quando o texto indica "Respostas gerenciadas fora do LinkedIn", a URL de destino não é exposta |
| Seniority | ⚠️ DERIVÁVEL | Só embutida no título (mesma limitação de `search_jobs`) |
| Employment type | ⚠️ PARCIAL | Texto livre (ex: "Tempo integral"), não enum estruturado |
| Workplace type | ⚠️ PARCIAL | Texto livre (ex: "Remoto"), não enum estruturado |
| Location | ✅ SIM | Texto completo (cidade, estado, país) |
| Salário | ⚠️ PARCIAL | Só texto livre, só quando o anunciante publica |
| Skills | ❌ **NÃO DISPONÍVEL como lista** | Só frase solta "N de M competências correspondem" — sem listar quais |
| Outros campos reais observados | ✅ | Estatísticas agregadas da empresa (crescimento de headcount, formação/experiência dos candidatos que se aplicaram) — dados de analytics do LinkedIn, texto/gráfico solto |

### Limitações principais
- Muito mais rico que `search_jobs`, mas ainda é **texto único não estruturado** — precisa de parsing por heurística de seções.
- **Apply URL / external URL nunca observadas** — este é o gap mais crítico para o objetivo do projeto.

---

## 5. Relação entre Post e Vaga

Quando um post de recrutador menciona uma vaga formal do LinkedIn, o `search_posts` **às vezes** embute um card de vaga no texto (título, empresa, local, "Ver vaga") e o `references[]` correspondente traz `kind=job` com `url=/jobs/view/{id}/`.

Classificação por cenário observado:

| Cenário | Classificação |
|---|---|
| Post referencia uma vaga formal do LinkedIn (card "Ver vaga" presente) | ✅ **Diretamente disponível** — job_id extraível de `references[]`, passível de `get_job_details` |
| Post contém link `lnkd.in/...` de "apply" para site externo | 🔗 **Precisa visitar URL** (HTTP fetch) — o MCP não resolve o redirect nem informa o destino |
| Post contém e-mail direto no texto (ex: "envie currículo para X@gmail.com") | ✅ **Diretamente disponível como texto**, mas requer parsing/regex de e-mail no corpo do post — não é campo estruturado |
| Post é só texto sem card de vaga nem link (ex: "estamos contratando, chama no DM") | ❌ **Não disponível** — não há vaga/link algum para seguir, só o autor do post |

**Nenhuma inferência foi feita sem evidência.** Em nenhum teste observamos um "objeto de attachment/entity" estruturado ligando post → vaga além do padrão `references[] kind=job`.

---

## 6. Contato do Recrutador (Author)

Testado com `get_person_profile(linkedin_username, sections="contact_info")` em um autor real de post de vaga.

| Dado pedido | Disponível? | Como |
|---|---|---|
| Nome | ✅ SIM | `sections.main_profile` (texto, primeira linha) |
| Profile URL | ✅ SIM | Campo `url` no top-level da resposta |
| Headline/cargo | ✅ SIM | Texto logo abaixo do nome |
| Empresa atual | ✅ SIM | Texto (seção "Sobre"/experiência atual) |
| Connection degree | ✅ SIM | Texto embutido (ex: "· 3º" = 3rd-degree) |
| `profile_urn` | ✅ SIM — **achado extra não pedido explicitamente, mas valioso** | Campo top-level `profile_urn` (ex: `ACoAAC...`), reaproveitável no parâmetro `profile_urn` de `send_message` (não usado aqui) |
| Contact info público (e-mail/telefone/redes) | ⚠️ **NÃO CONFIRMADO** | A seção `contact_info` solicitada retornou o **mesmo conteúdo** de `main_profile` (sem e-mail/telefone/site distintos) neste teste. Não ficou claro se (a) esse perfil simplesmente não publicou contato público, ou (b) a extração do modal "Dados de contato" não está funcionando de forma confiável. **Precisa ser retestado com um perfil que tenha contato público conhecido antes de confiar nesse dado.** |
| E-mail | ❌ **NÃO OBSERVADO** neste teste (ver acima) | — |

**Conclusão:** dá para identificar e linkar o recrutador (nome, headline, URL do perfil) com alta confiança. Contato direto (e-mail/telefone) **não foi confirmado como disponível de forma confiável** — tratar como "possivelmente derivável", não como garantido.

---

## 7. Necessidade de Web Fetcher

| Cenário | Classificação |
|---|---|
| Vaga formal do LinkedIn (via `search_jobs`/`search_posts` → job_id) | **A/B** — `get_job_details` já resolve título, descrição, local, empresa |
| Apply URL / external application URL de uma vaga do LinkedIn | **C ou D** — não exposta por nenhuma tool; só existiria clicando o botão "Candidatar-se" na página real (ação de UI que a tool não expõe hoje). Provavelmente **D (Playwright)**, já que o destino pode depender de JS/redirect client-side; não confirmado sem teste adicional fora do escopo deste spike (não fizemos o clique). |
| Link `lnkd.in/...` embutido em post | **C** — candidato claro a HTTP fetch simples (seguir redirect HTTP 301/302 do link encurtado) — provavelmente **não** precisa de browser, pois `lnkd.in` costuma ser um simples redirecionador HTTP. A ser validado na fase de implementação com uma chamada HTTP real (fora do escopo deste spike, que é só leitura via MCP). |
| Site próprio da empresa mencionado como texto solto (ex: "codevagas.dev", "freelanly.com") | **C ou D** — depende se o site é estático (C, HTTP fetch simples) ou SPA client-side (D, Playwright). Não testado neste spike. |
| E-mail direto no post | Nenhum fetch necessário — já é o "contato final" |

**Conclusão:** Web Fetcher (HTTP simples) **será necessário** para resolver links `lnkd.in` e sites externos mencionados em posts. Playwright/browser **pode** ser necessário para casos JS-only (ex.: capturar o destino real do botão "Candidatar-se" de uma vaga do LinkedIn, ou sites de carreira em SPA) — mas isso não foi confirmado neste spike e deve ser validado depois, sem implementar ainda.

---

## 8. Paginação e Limites (execução diária)

| Pergunta | Resposta |
|---|---|
| Existe paginação real (cursor)? | ❌ Não. Ambas as tools (`search_posts`, `search_jobs`) usam `max_pages` (1–10) que controla **profundidade de scroll**, não paginação por cursor/token. |
| Cursor? | ❌ Não existe. Não há como "retomar de onde parou" de forma determinística. |
| Limite por chamada? | `max_pages` máx. 10 em ambas. Em 1 página (`max_pages=1`): observamos ~3–6 posts/vagas por chamada nos testes. Volume cresce com `max_pages`, mas não foi medido o total máximo neste spike (propositalmente, para não fazer scraping em massa). |
| Filtro de recência? | ✅ Sim em ambas. `search_posts`: `date_posted` = `past-24h`/`past-week`/`past-month` (aceita também os spellings de `search_jobs`). `search_jobs`: `date_posted` = `past_hour`/`past_24_hours`/`past_week`/`past_month`. |
| Podemos buscar só últimas 24h? | ✅ Sim, `past-24h` (posts) / `past_24_hours` (jobs) — testado com sucesso em `search_posts` (`past-week` usado no teste; `past-24h` está documentado e aceito pelo mesmo parâmetro). |
| `search_posts` e `search_jobs` se comportam diferente? | Mesma "forma" de payload (`url`/`sections`/`job_ids`/`references`), mas `search_jobs` tem mais filtros estruturados (job_type, experience_level, work_type, easy_apply, sort_by) que `search_posts` não tem. |

**Implicação para execução diária:** sem cursor nem ID de post, a única estratégia viável de deduplicação é: (1) usar `date_posted=past-24h`/`past_hour` para reduzir sobreposição, e (2) manter um hash/fingerprint próprio do texto normalizado do post (já que não há ID) ou do `job_id` (que este sim é estável) para não reprocessar o mesmo conteúdo.

---

## 9. Erros e Autenticação (observado)

**Observado neste spike:**
- Erros de validação de tipo do próprio protocolo MCP/Pydantic quando um argumento tem tipo errado (ex.: `job_id` enviado como inteiro em vez de string, ou parâmetro inexistente como `limit` em `search_jobs`) → resposta `isError: true` com mensagem clara do Pydantic.
- Nenhum erro de sessão expirada, rate limiting, timeout, "browser busy" ou bloqueio do LinkedIn foi observado — a sessão autenticada estava saudável durante todo o spike (poucas chamadas, baixo volume).

**Documentado oficialmente pelo projeto (README, não testado por nós propositalmente):**
- `"No valid LinkedIn session is available in Docker"` — sessão expirada ou não encontrada; solução: refazer `--login --login-viewer`.
- Chamadas concorrentes de múltiplos clientes MCP são serializadas; um cliente que espera demais recebe mensagem de **"browser is busy"** e deve tentar novamente.
- Timeouts configuráveis: `--timeout` (operação de página, default 5000ms) e `--tool-timeout` (execução completa da tool, default 180s) — cold starts do Chromium ou scrapes pesados podem estourar o default.
- LinkedIn pode exigir confirmação de login via app mobile ou exibir captcha durante `--login` — resolvido manualmente pelo usuário no viewer.
- Resultado vazio é um comportamento possível (não é necessariamente erro) — ex.: filtros muito restritivos (como visto no teste com `work_type=remote` + `experience_level=mid_senior` + `location=Brasil`, que retornou `job_ids: []` apesar de haver 1 vaga nas referências — mais um indício de que o parsing de `job_ids` tem lacunas, não necessariamente que o resultado é vazio).

---

## 10. DTO Recomendado (baseado nos dados reais)

**Importante:** o DTO sugerido pelo usuário foi **ajustado** com base no que foi realmente confirmado — vários campos do modelo original (`PostUrl`, `ApplyUrl` garantido, etc.) **não têm garantia de preenchimento** e precisam ser `nullable` com uma flag de origem/confiabilidade.

```csharp
public enum FieldConfidence
{
    Direct,      // veio direto do MCP, estruturado ou via parsing determinístico
    Derived,     // inferido por heurística de texto (ex: senioridade no título)
    NeedsEnrichment, // precisa de get_job_details, get_person_profile ou WebFetcher
    Unavailable  // confirmado que o MCP não expõe isso
}

public sealed record JobCandidate
{
    // --- Identidade e origem ---
    public required string Source { get; init; }         // "search_posts" | "search_jobs"
    public string? SourceId { get; init; }                // job_id (estável, quando fonte = search_jobs/get_job_details). NULL para posts (sem ID de post disponível).

    // --- Campos DIRETOS (confirmados no payload real) ---
    public string? Title { get; init; }                   // direto em search_jobs/get_job_details; derivado (parsing) em search_posts
    public string? Company { get; init; }                 // direto em ambas as fontes
    public string? Location { get; init; }                // direto em ambas
    public string? Description { get; init; }              // completo só via get_job_details; resumo/trecho em search_posts (texto do post)
    public string? JobUrl { get; init; }                   // direto: /jobs/view/{id}/ quando existe job vinculado
    public string? AuthorName { get; init; }                // direto em search_posts (texto) e get_person_profile
    public string? AuthorHeadline { get; init; }            // direto (texto) quando disponível
    public string? AuthorProfileUrl { get; init; }          // direto via references[kind=person]
    public string? AuthorProfileUrn { get; init; }          // direto via get_person_profile.profile_urn (achado extra)

    // --- Campos DERIVADOS (heurística sobre texto, sem garantia) ---
    public string? SeniorityRaw { get; init; }              // ex: "PL", "Sr", "Pleno" — extraído do título por regex
    public string? WorkplaceTypeRaw { get; init; }          // ex: "Remoto"/"Híbrido"/"Presencial" — texto livre, não enum
    public string? EmploymentTypeRaw { get; init; }         // ex: "Tempo integral" — texto livre
    public DateTimeOffset? PublishedAtApprox { get; init; }  // aproximado a partir de string relativa ("há 2 dias") + timestamp da coleta; NÃO é data exata do LinkedIn

    // --- Campos que DEPENDEM DE ENRICHMENT (chamada adicional) ---
    public string? PostUrl { get; init; }                   // NÃO DISPONÍVEL hoje (sem ID/permalink de post) — mantido nullable para o dia em que o MCP expuser
    public string? ApplyUrlRaw { get; init; }                // link cru (ex: lnkd.in/xxx) extraído por regex do texto do post, ANTES de resolver
    public string? ApplyUrlResolved { get; init; }            // preenchido só depois do WebFetcher seguir o redirect
    public string? ContactEmailRaw { get; init; }             // extraído por regex quando o post contém e-mail em texto livre

    // --- Metadados de qualidade/rastreabilidade ---
    public required DateTimeOffset CollectedAt { get; init; }  // quando a nossa aplicação coletou (usado para dedup/janela de 24h, já que o MCP não dá cursor)
    public string? RawRelativeTimestamp { get; init; }         // string original ("há 1 semana") preservada para auditoria
}
```

### Por que os campos mudaram em relação à sugestão original
- `PostUrl` foi mantido, mas documentado como **não disponível hoje** — não removi porque pode ser reavaliado se uma versão futura do MCP expuser URN de activity.
- `ApplyUrl` foi **desdobrado em dois campos** (`ApplyUrlRaw` / `ApplyUrlResolved`) porque o valor cru (encurtado) e o valor resolvido (via fetch) têm confiabilidade e origem diferentes — misturar os dois esconderia que um depende de uma chamada HTTP extra.
- Adicionei `AuthorProfileUrn`, que **não estava no modelo original** mas é um dado real e valioso descoberto no spike (útil para uma futura feature de contato direto via `send_message`, se algum dia decidirmos usar — não implementado agora).
- Adicionei `CollectedAt` e `RawRelativeTimestamp` porque, sem data absoluta nem cursor do MCP, **a aplicação precisa da sua própria marca de tempo de coleta** para lógica de dedup/janela de 24h — isso é uma necessidade descoberta diretamente da limitação real do contrato, não uma "melhoria" arbitrária.
- Não criei enums fortes para senioridade/modalidade/tipo de emprego porque **o MCP não retorna enums** — são strings livres; forçar um enum na entrada esconderia a real imprecisão da fonte. Ficam como `*Raw` até que a aplicação faça sua própria normalização (fora do escopo deste spike).

---

## 11. Riscos

- **MCP comunitário, não oficial:** dependente de scraping de HTML/DOM do LinkedIn. Qualquer mudança de layout no site pode quebrar o parsing (o próprio projeto reconhece isso no README e por isso recomenda sempre a versão `@latest`/imagem mais recente).
- **Ausência de schema de saída tipado:** todo o contrato de dados hoje é "reverse-engineered" a partir de exemplos reais — não há garantia contratual do MCP de que os campos permanecerão estáveis entre versões.
- **Texto não estruturado como formato dominante:** aumenta a complexidade e fragilidade da camada de parsing na aplicação .NET (regex/heurísticas sujeitas a falso positivo/negativo).
- **Sem cursor/paginação real:** risco de reprocessar os mesmos posts/vagas em execuções diárias se a estratégia de dedup (hash de texto/job_id + janela de recência) não for bem implementada.
- **Apply URL/External URL não disponíveis diretamente:** para o objetivo final (permitir candidatura rápida), será necessário enriquecimento adicional (Web Fetcher e possivelmente browser automation), aumentando a complexidade e o tempo de execução por vaga.
- **Contato do recrutador não confiável:** e-mail/telefone não confirmados como disponíveis — não montar a feature de "abordagem direta" assumindo que sempre existirá esse dado.
- **Risco de conta:** o próprio projeto alerta que o uso de automação pode violar os termos do LinkedIn e levar a restrições de conta. Uso deve continuar sendo de baixo volume (o que já seguimos neste spike).
- **Serialização de chamadas:** todas as tool calls passam por uma fila que compartilha um único navegador — uma aplicação rodando diariamente em lote precisa espaçar chamadas, não paralelizar agressivamente.
