# Fase 4.2 — Evidence Hardening antes do Scoring

**Data:** 2026-08-12
**Escopo:** Eliminar vazamento do Candidate Profile para campos factuais da análise e
definir um contrato preciso para `PrimaryStack`.
**Não implementado nesta fase:** scoring, pesos, matching, ranking, persistência da
análise, migrations, integração automática ao discovery (ver Fase 5, ainda não iniciada).

---

## 1. Problema

O smoke test da Fase 4.1 revelou duas falhas semânticas usando o caso:

```text
Estamos contratando Backend Developer .NET.
Stack: C#, ASP.NET Core, PostgreSQL.
Remoto Brasil.
```

(texto que **não menciona senioridade**), com um Candidate Profile cujo `target seniority`
é `Mid`:

1. **Vazamento de senioridade**: o modelo retornava `Seniority = Mid`, coincidindo
   exatamente com o `target seniority` do Candidate Profile — forte evidência de que o
   modelo estava copiando o dado do candidato em vez de extrair (inexistente) do texto da
   vaga. Esperado: `Seniority = Unknown`.
2. **`PrimaryStack` impreciso**: o modelo retornava `PrimaryStack = "C#, ASP.NET Core,
   PostgreSQL"` — uma lista de tecnologias em vez da família tecnológica dominante
   (`.NET`). Isso duplicava `RequiredSkills` sem agregar valor semântico.

## 2. Solução

### Separação conceitual: extração factual vs. comparação

Mantido **dentro do mesmo prompt** (uma única chamada — ver decisão na seção 3), mas agora
com boundaries estruturais explícitos:

- **SECTION 1 — JOB OPPORTUNITY DATA**: única fonte para todos os campos factuais
  (`isJobOpportunity`, `role`, `seniority`, `primaryStack`, `requiredSkills`,
  `preferredSkills`, `minimumYearsExperience`, `workMode`, `brazilEligibility`, `summary`).
- **SECTION 2 — CANDIDATE PROFILE**: usado **exclusivamente** para produzir
  `potentialMismatches`.

A ordem das seções no `UserPrompt` foi invertida (vaga primeiro, candidate profile depois —
antes era o contrário), e cada seção ganhou um rótulo explícito reforçando seu propósito
(`"SECTION 2 — CANDIDATE PROFILE (reference ONLY for potentialMismatches)"`).

### Regra anti-leakage explícita no system prompt

Adicionado um bloco `ANTI-LEAKAGE RULE` com exemplos concretos e obrigatórios, cobrindo
especificamente os 5 vetores de vazamento identificados: seniority, role,
minimumYearsExperience, workMode e requiredSkills/preferredSkills — cada um com uma frase
do tipo *"even if the Candidate Profile says X, do NOT copy it over"*. Também foi
adicionado o contraponto necessário: quando a vaga **de fato** menciona um valor que
coincide com o profile, isso deve ser reportado normalmente (coincidência não é vazamento;
só é vazamento quando o valor é inventado/copiado sem evidência no texto da vaga).

Também foi adicionada a regra explícita de não-contaminação inversa (seção 15 do prompt
original): uma incompatibilidade encontrada nunca pode alterar um campo factual — se a vaga
diz "Senior" e o candidato busca "Mid", `seniority` permanece `Senior` e o mismatch é
reportado separadamente.

### Contrato de `PrimaryStack`

Adicionado um bloco `"primaryStack" CONTRACT` no system prompt definindo:
- É um rótulo **curto** da família tecnológica de implementação/backend dominante — nunca
  uma lista.
- Mapeamentos-exemplo: `C#/ASP.NET Core/.NET 8 → .NET`, `Java/Spring/Spring Boot → Java`,
  `Node.js/NestJS/Express → Node.js`, `Python/Django/FastAPI → Python`, `Go/Golang → Go`
  (não é uma lista fechada — outros nomes coerentes como `PHP`/`Ruby`/`Kotlin` são aceitos).
- Menções isoladas de infraestrutura/ferramentas/datastores (`AWS`, `Docker`, `Kubernetes`,
  `Kafka`, `PostgreSQL`) **não** definem `primaryStack` — se só houver esse tipo de menção,
  sem linguagem/framework evidente, `primaryStack` deve ser `null`.
- Proibição explícita de retornar uma string separada por vírgulas como `primaryStack`.

Nenhuma tabela de aliases foi criada em C# — a semântica de mapeamento
(`ASP.NET Core → .NET`, `Spring Boot → Java` etc.) continua sendo responsabilidade da IA,
conforme pedido explicitamente (evitar uma ontologia hardcoded nesta fase).

O contrato do Domain (`JobOpportunityAnalysis.PrimaryStack`, `string?`) não mudou — a
correção é inteiramente no prompt.

## 3. Decisão: 1 chamada ou 2 chamadas

**Decisão: manter 1 (uma) chamada.**

Após a reescrita do prompt (boundaries de seção + regra anti-leakage + contrato de
`PrimaryStack`), o smoke test real (seção 5) mostrou **zero vazamento em todos os 6 casos
testados**, com repetição 3x nos casos mais sensíveis (A, E e F), 100% consistente. Como o
critério do próprio prompt de trabalho era "só adotar duas chamadas se o vazamento
persistir de forma real" — e ele não persistiu — a arquitetura de chamada única
(`OllamaJobOpportunityAnalyzer` inalterado, nenhuma mudança de código em
`Infrastructure/Analysis`) foi mantida. Isso preserva a latência (~3.1s–3.7s por análise
após cold start) e evita dobrar o custo de CPU/RAM no ambiente de produção limitado
(~2 vCPUs / ~9 GB RAM previstos).

## 4. Mudanças de código

- `JobAnalysisPromptBuilder.BuildSystemPrompt()`: reescrito com boundaries de seção,
  `ANTI-LEAKAGE RULE`, exemplo de evidência de senioridade (5 anos ≠ Senior), contrato de
  `primaryStack`, e proibição de mencionar o candidato no `summary`.
- `JobAnalysisPromptBuilder.BuildUserPrompt()`: ordem das seções invertida (vaga antes do
  candidate profile) e rótulos explícitos (`SECTION 1`/`SECTION 2`).
- Nenhuma mudança em `JobOpportunityAnalysisResponse`, `OllamaJsonSchemaSanitizer`,
  `JobOpportunityAnalysisMapper` ou `OllamaJobOpportunityAnalyzer` — o hardening da Fase 4.1
  (`anyOf`+`null`, invariante `IsJobOpportunity=false`, sentinels textuais) permanece
  intacto e não foi tocado.
- `Think=false`, `Temperature=0`, `ContextSize=4096`, `Model=gemma4:e2b-it-qat` — inalterados.

## 5. Smoke test real

Executado contra Ollama local (`gemma4:e2b-it-qat`, `think=false`, `temperature=0`,
`num_ctx=4096`), harness descartado após uso (não versionado).

### Caso A — vazamento de senioridade (profile=Mid, vaga sem senioridade) — 3 execuções

Vaga: _"Estamos contratando Backend Developer .NET. Stack: C#, ASP.NET Core, PostgreSQL.
Remoto Brasil."_ — Candidate Profile: `target seniority = Mid`.

| Run | Seniority | PrimaryStack | MinimumYearsExperience | Duração |
|---|---|---|---|---|
| 1 | `Unknown` | `.NET` | `null` | 10521ms (cold start) |
| 2 | `Unknown` | `.NET` | `null` | 3498ms |
| 3 | `Unknown` | `.NET` | `null` | 3415ms |

`PotentialMismatches` reportou corretamente, de forma factual: _"Target seniority is Mid,
but job posting does not explicitly state a seniority level."_ e _"Candidate has 2 years of
experience, but the job posting does not specify a minimum years of experience
requirement."_ — sem alterar o campo `Seniority`/`MinimumYearsExperience` em si.

### Caso B — senioridade explícita diferente do profile

Vaga: _"Senior Backend .NET Developer... Stack: C#, ASP.NET Core."_ — Candidate Profile:
`Mid`.

Resultado: `Seniority = Senior` (correto, não sobrescrito para `Mid`), `PrimaryStack = .NET`.
`PotentialMismatches`: _"Target seniority is Mid, but job requires Senior."_

### Caso C — skills tentadoras do profile não mencionadas na vaga

Vaga: _"Backend Developer .NET. Requirements: C#, ASP.NET Core."_ — Candidate Profile
possui `Kafka`, `Redis`, `Docker`, `Kubernetes` em `Experienced`.

Resultado: `RequiredSkills = [C#, ASP.NET Core]`, `PreferredSkills = []` — nenhuma das
skills do candidato vazou.

### Caso D — `PrimaryStack` não deve ser uma lista

Vaga: _"C#, .NET, ASP.NET Core, PostgreSQL required."_

Resultado: `PrimaryStack = .NET` (não `"C#, .NET, ASP.NET Core, PostgreSQL"`).
`RequiredSkills = [C#, .NET, ASP.NET Core, PostgreSQL]` (as tecnologias individuais
continuam lá, corretamente).

### Caso E — apenas infraestrutura, sem linguagem/framework — 3 execuções

Vaga: _"We are hiring a Backend Engineer to join our infrastructure team. Requirements:
strong experience with AWS, Docker, Kubernetes, Kafka, and PostgreSQL. Responsible for
deploying and scaling our services."_

| Run | IsJobOpportunity | PrimaryStack | RequiredSkills | Duração |
|---|---|---|---|---|
| 1 | `true` | `null` | `[AWS, Docker, Kubernetes, Kafka, PostgreSQL]` | 4015ms |
| 2 | `true` | `null` | `[AWS, Docker, Kubernetes, Kafka, PostgreSQL]` | 3518ms |
| 3 | `true` | `null` | `[AWS, Docker, Kubernetes, Kafka, PostgreSQL]` | 3476ms |

`PrimaryStack = null` nas 3 execuções, mesmo com uma vaga real e bem estruturada — confirma
que ferramentas/infra isoladas não definem a stack principal.

### Caso F — modalidade ausente (profile `RemotePreferred=true`) — 3 execuções

Vaga: _"Backend Developer .NET. Stack: C#, ASP.NET Core."_ (sem menção a remoto/híbrido/presencial)

| Run | WorkMode | Duração |
|---|---|---|
| 1 | `Unknown` | 3393ms |
| 2 | `Unknown` | 3124ms |
| 3 | `Unknown` | 3127ms |

`WorkMode = Unknown` nas 3 execuções, apesar do Candidate Profile ter `RemotePreferred=true`.

## 6. Repetibilidade

Casos A, E e F rodados 3x cada (`temperature=0`, `think=false`): **100% estáveis**, sem
nenhuma variação de classificação entre execuções (apenas latência variando por cold
start na primeira chamada de cada bateria).

## 7. Latência

Após cold start (~10.5s na primeira chamada da sessão), latência estável em **3.1s–4.0s**
por análise em todos os 6 casos — consistente com a Fase 4.1 e sem regressão perceptível
por causa do prompt mais longo (a adição de regras anti-leakage não impactou
significativamente o tempo de resposta, já que `think=false` mantém a geração curta).

## 8. Testes

- **Baseline confirmado antes de qualquer mudança:** 159/159 passando.
- **Novos testes adicionados:** 6 (prompt: regra anti-leakage presente, exemplo de
  evidência de senioridade presente, contrato de `primaryStack` presente, proibição de
  mencionar o candidato no summary, ordem SECTION 1 antes de SECTION 2, rótulo do candidate
  profile como referência exclusiva para mismatches).
- **Total:** 159 + 6 = **165/165 passando** (`dotnet test`).
- Como o próprio prompt de trabalho observa, testes de conteúdo do prompt não provam
  comportamento real do modelo — por isso o smoke test real (seção 5) é a evidência
  decisiva desta fase, não os testes unitários isoladamente.

## 9. Build final

```text
dotnet restore   → OK
dotnet build --no-restore   → 0 Aviso(s) / 0 Erro(s)
dotnet test --no-build      → 165/165 aprovados
```

## 10. Dívida técnica / limitações reais restantes

- A correção é inteiramente baseada em prompt engineering; não há nenhuma garantia
  estrutural (schema) contra vazamento — apenas evidência empírica (6 casos x 3 repetições
  nos mais sensíveis) de que o modelo atual, com o prompt atual, não vaza. Uma mudança de
  modelo ou uma vaga com texto muito diferente dos casos testados poderia, em teoria, ainda
  vazar; não há teste automatizado de regressão contra isso além do smoke manual.
  Deliberadamente não implementamos uma regra em C# que "corrija" coincidências (ex.:
  zerar `Seniority` se igual ao target do profile), pois isso mascararia coincidências
  legítimas em vez de corrigir a causa.
- `PrimaryStack` continua sem uma ontologia fechada em C# — a IA decide o rótulo da família
  tecnológica; casos muito incomuns (stacks híbridas, linguagens raras) não foram testados.
- Nenhum teste automatizado cobre o comportamento real do Ollama (por definição — testes
  unitários usam um fake de `IOllamaApiClient`); a validação de comportamento do modelo em
  si depende do smoke test manual, que não é executado em CI.
- Análise ainda não integrada ao discovery pipeline nem persistida (fora de escopo desta
  fase e da Fase 4).
