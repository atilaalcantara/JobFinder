# Fase 4.1 — Hardening do Structured Output antes do Scoring

**Data:** 2026-08-12
**Escopo:** Corrigir o risco de alucinação introduzido pela combinação `required + null removido`
no Structured Output da Fase 4, preservando a compatibilidade com o grammar do Ollama.
**Não implementado nesta fase:** scoring, pesos, matching, ranking, persistência da análise,
migrations, integração automática ao discovery (ver Fase 5, ainda não iniciada).

---

## 1. Problema original

Na Fase 4, o schema JSON "idiomático" gerado pelo `System.Text.Json` para propriedades
anuláveis usava uniões de tipo no formato `"type": ["string", "null"]` — um **array** como
valor de `"type"`. Esse formato específico fazia o motor de grammar do Ollama falhar com:

```text
Failed to initialize samplers: failed to parse grammar
```

A correção da Fase 4 foi remover `null` das uniões e marcar todas as propriedades como
`required`. Isso resolveu o grammar, mas criou um risco real: campos onde "eu não sei"
é um estado legítimo (ex.: `MinimumYearsExperience` quando a vaga não menciona anos)
deixaram de poder ser `null` — o schema passou a exigir sempre um `number`. Um modelo
pequeno e quantizado (`gemma4:e2b-it-qat`), forçado a preencher um campo obrigatório sem
dado real, tende a inventar um valor (ex.: `1`, `2`, `3`) só para satisfazer o schema.

Isso é inaceitável porque a Fase 5 (Scoring Engine) dependerá de distinguir corretamente
`valor conhecido` de `desconhecido` — um "2 anos" inventado seria indistinguível de um "2
anos" real vindo do texto da vaga, corrompendo silenciosamente o scoring futuro.

## 2. Spike — o que foi testado no Ollama real antes de decidir

Testado via `curl` direto contra `http://127.0.0.1:11434/api/chat`, sempre com
`gemma4:e2b-it-qat`, `think=false`, `temperature=0` (configuração de produção, inalterada):

| Forma testada | Resultado |
|---|---|
| `"type": ["string", "null"]` (array) | **Falha**: `Failed to initialize samplers: failed to parse grammar` (já conhecido da Fase 4) |
| `"anyOf": [{"type": "number"}, {"type": "null"}]`, campo isolado | **Funciona.** Retornou `null` corretamente quando o texto não menciona anos, de forma consistente em 3 execuções. |
| `"anyOf": [...]` no schema completo (11 propriedades, todas `required`, prompt real do projeto) | **Funciona.** `minimumYearsExperience: null` correto, demais campos preenchidos corretamente. |
| `"anyOf"` para campos string (`role`, `primaryStack`) em um caso ambíguo | **Funciona tecnicamente**, mas o modelo por vezes preferiu escrever o **literal de texto `"Unknown"`** em vez de emitir JSON `null` — mesmo o schema permitindo null. Tratado no mapper (ver seção 4). |

Conclusão do spike: **`anyOf` com um branch `{"type": "null"}` é aceito pelo grammar do
Ollama e permite ao modelo responder `null` de verdade mesmo com a propriedade marcada
como `required`** (`required` exige que a *chave* esteja presente no JSON, não que o
*valor* seja não-nulo). Isso evita a necessidade de reestruturar o wire DTO com flags de
presença (`fooKnown: bool`) sugeridas como alternativa no prompt original — a solução mais
simples e mais próxima do Domain (que já usa `decimal?`/`string?`) funcionou.

Também foi confirmado que **arrays não precisam desse tratamento**: no Domain, ausência de
itens já é representada por lista vazia (`[]`), nunca `null` — então `requiredSkills`,
`preferredSkills` e `potentialMismatches` continuam como `"type": "array"` simples, sem
`anyOf`. Enums (`Seniority`, `WorkMode`, `BrazilEligibility`) já têm um valor `Unknown` e
nunca precisaram de `null`.

## 3. Solução escolhida

### Wire contract (`JobOpportunityAnalysisResponse`)

**Nenhuma mudança de forma** — os campos continuam `string?`/`double?` como já eram na
Fase 4. Toda a correção está em *como o schema é gerado* a partir desse mesmo tipo.

### `OllamaJsonSchemaSanitizer` (reescrito)

O transform de schema (`TransformSchemaNode`) agora distingue dois casos ao encontrar uma
união de tipo contendo `"null"`:

- **Campo escalar** (`string`/`number`/`boolean`) → vira `"anyOf": [{"type": "<tipo>"}, {"type": "null"}]`.
  Aplicado a `role`, `primaryStack`, `minimumYearsExperience`.
- **Campo array** → `"null"` é apenas removido, tipo permanece `"array"` simples (sem `anyOf`).

`required` continua sendo aplicado a **todas** as propriedades de nível superior (mantém a
correção da Fase 4 contra omissão silenciosa de campos pelo modelo). `pattern` continua
removido (só existia combinado com a união string/number do `double?`, sem sentido isolado).

A classe foi tornada `public` (era `internal`) e ganhou dois membros públicos reutilizáveis
para permitir testes de schema sem duplicar a configuração de serialização:

```csharp
public static readonly JsonSerializerOptions SerializerOptions = ...; // fonte única
public static JsonNode BuildSchema<T>() => ...; // gera + sanitiza em uma chamada
```

`OllamaJobOpportunityAnalyzer` foi atualizado para consumir esses dois membros em vez de
duplicar a construção do `JsonSerializerOptions`/schema — elimina risco de o schema de
geração e as opções de desserialização divergirem no futuro.

### `JobOpportunityAnalysisMapper` (invariantes adicionados)

1. **Sentinel textual → null.** O spike mostrou que o modelo às vezes escreve o literal
   `"Unknown"`, `"N/A"` ou `"none"` (case-insensitive) em `role`/`primaryStack` em vez de
   JSON `null`. Um novo helper `NormalizeIdentifier` trata esses literais (comparação exata,
   não substring — `"Unknown Systems Backend Developer"` continua um valor real) como `null`.
2. **Invariante `IsJobOpportunity=false`.** Após montar o resultado, se
   `IsJobOpportunity == false`, todos os campos "como se fosse vaga" são forçados para o
   estado neutro (`Role=null`, `Seniority=Unknown`, `PrimaryStack=null`,
   `RequiredSkills=[]`, `PreferredSkills=[]`, `MinimumYearsExperience=null`,
   `WorkMode=Unknown`, `BrazilEligibility=Unknown`, `PotentialMismatches=[]`), **mesmo que o
   wire response tenha preenchido algo** (o modelo pequeno às vezes "vazava" as próprias
   skills do candidate profile para `preferredSkills` em posts que não são vagas — ver
   evidência real na seção 5, Caso C). `Summary` é preservado (pode explicar por que o
   conteúdo não foi classificado como oportunidade). Isso remove a dependência de
   "consumidores devem lembrar de checar `IsJobOpportunity` antes de ler o resto" — o
   próprio resultado já garante o estado seguro.

### `JobAnalysisPromptBuilder` (ajuste de instruções)

- A regra genérica antiga ("prefira `Unknown`, null ou lista vazia") foi substituída por
  instruções específicas por tipo de campo: enums → `Unknown`; `role`/`primaryStack`/
  `minimumYearsExperience` → JSON `null` explicitamente (nunca o texto `"Unknown"`/`"N/A"`);
  listas → vazias. Reduz (mas não elimina sozinho — daí o tratamento no mapper) a chance do
  literal `"Unknown"` aparecer.
- Nova regra explícita: `requiredSkills`/`preferredSkills` devem vir **somente** do texto da
  oportunidade, nunca do bloco do candidate profile — corrige uma hallucination real
  observada no spike (o modelo listava as skills do candidate profile como `preferredSkills`
  da vaga quando o texto da vaga não mencionava nenhuma).

Nenhuma mudança em `Think`, `Temperature`, `NumCtx` ou no adapter `OllamaJobOpportunityAnalyzer`
além da centralização do schema/serializer já descrita.

## 4. Invariants — resumo

| Situação | Comportamento garantido |
|---|---|
| Vaga não menciona anos de experiência | `MinimumYearsExperience = null` (nunca um número inventado) |
| Vaga menciona "3+ years" | `MinimumYearsExperience = 3` |
| Modelo escreve `"Unknown"`/`"N/A"`/`"none"` em `role`/`primaryStack` | Mapeado para `null` |
| `IsJobOpportunity = false` | Todos os campos secundários normalizados para o estado neutro, independentemente do que o wire response contenha; `Summary` preservado |
| `requiredSkills`/`preferredSkills` não mencionados no texto da vaga | Lista vazia (nunca preenchido com skills do candidate profile) |

## 5. Testes

- **Baseline confirmado antes de qualquer mudança:** 134/134 passando.
- **Novos testes adicionados:** 25 (mapper: unknown/known/negativo/sentinels textuais/substring
  não é sentinel/invariante `IsJobOpportunity=false` limpa tudo/`Summary` preservado/caminho
  feliz preserva tudo; schema: nenhum `"type"` como array em qualquer profundidade, todas as
  propriedades em `required`, campos escalares opcionais usam `anyOf` com branch `null`,
  campos de lista nunca são nuláveis, `isJobOpportunity` é boolean simples, enums não têm
  `anyOf`, nenhum `pattern` remanescente, geração do schema é determinística).
- **Total:** 134 + 25 = **159/159 passando** (`dotnet test`).

## 6. Smoke test real

Executado contra Ollama local (`gemma4:e2b-it-qat`, `think=false`, `temperature=0`,
`num_ctx=4096`), harness descartado após uso (não versionado).

### Caso A — anos NÃO informados (repetido 3x para checar repetibilidade)

Texto: _"Estamos contratando Backend Developer .NET. Stack: C#, ASP.NET Core, PostgreSQL.
Remoto Brasil."_ (sem qualquer menção a anos de experiência)

| Run | MinimumYearsExperience | Duração |
|---|---|---|
| 1 | `null` | 8835ms (cold start) |
| 2 | `null` | 3031ms |
| 3 | `null` | 3068ms |

Nas 3 execuções: `IsJobOpportunity=true`, `Role=Backend Developer`, `Seniority=Mid`,
`PrimaryStack=C#, ASP.NET Core, PostgreSQL`, `RequiredSkills=[C#, ASP.NET Core, PostgreSQL]`,
`PreferredSkills=[]` (correto — texto não menciona nenhum diferencial; sem vazamento das
skills do candidate profile, confirmando o fix do prompt). **Nenhum número inventado em
nenhuma das 3 execuções.**

### Caso B — anos informados

Texto: _"...Requires 3+ years of experience with C# and ASP.NET Core."_

Resultado: `MinimumYearsExperience = 3` ✅. `PotentialMismatches` corretamente reportou
"minimumYearsExperience: 3 vs candidate experience: 2 years".

### Caso C — conteúdo ambíguo

Texto: _"Estamos em busca de profissionais talentosos para compor nosso time de tecnologia.
Venha fazer parte da nossa jornada!"_ (sem stack, sem requisitos, sem estrutura de vaga formal)

Resultado: `IsJobOpportunity = false` (classificação razoável — texto vago demais para ser
uma vaga formal), e graças ao invariante do mapper: `Role=null`, `Seniority=Unknown`,
`PrimaryStack=null`, `RequiredSkills=[]`, `PreferredSkills=[]`, `MinimumYearsExperience=null`,
`WorkMode=Unknown`, `BrazilEligibility=Unknown`, `PotentialMismatches=[]`. `Summary`
preservado, explicando o post. **Sem invenção, sem vazamento de dados do candidate profile.**

### Caso D — post não-vaga

Texto sobre reflexões de contratação (não é uma vaga). Resultado: `IsJobOpportunity = false`
com todos os campos secundários limpos, igual ao Caso C.

## 7. Verificação de `think=false`

Não alterado nesta fase. Reconfirmado indiretamente pelas latências observadas no smoke
test (3.0s–3.3s após o cold start, consistentes com reasoning desligado) e pelos testes
unitários já existentes da Fase 4 (`OllamaJobOpportunityAnalyzerTests`), que continuam
passando sem modificação.

## 8. Build final

```text
dotnet restore   → OK
dotnet build --no-restore   → 0 Aviso(s) / 0 Erro(s)
dotnet test --no-build      → 159/159 aprovados
```

## 9. Dívida técnica / limitações reais restantes

- O modelo pequeno ainda ocasionalmente prefere sentinels textuais (`"Unknown"`, `"N/A"`)
  em vez de JSON `null` para campos string, apesar da instrução explícita no prompt — mitigado
  no mapper (`NormalizeIdentifier`), mas não eliminado na origem (característica de modelos
  quantizados pequenos, não um bug do projeto).
- Nenhum teste automatizado cobre o comportamento real do Ollama (por definição — testes
  unitários usam um fake de `IOllamaApiClient`); a validação de comportamento do modelo em si
  depende do smoke test manual, que não é executado em CI.
- Análise ainda não integrada ao discovery pipeline nem persistida (fora de escopo desta fase
  e da Fase 4).
