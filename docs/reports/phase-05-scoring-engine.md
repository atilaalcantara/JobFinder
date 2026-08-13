# Fase 5 — Scoring Engine determinístico

**Data:** 2026-08-12
**Escopo:** Transformar `JobOpportunityAnalysis` (IA) + `CandidateProfile` em um
`JobOpportunityScore` 100% determinístico, calculado inteiramente em C#.
**Não implementado nesta fase:** integração ao discovery pipeline, persistência do score,
Telegram, Web Enrichment, categorias de exibição (Excellent/Good/Medium/Poor).

---

## 1. Arquitetura

```text
Domain (tipos puros, sem lógica)
├── ScoreComponentStatus.cs   — enum: Matched, Partial, Missing, Unknown, NotApplicable, Incompatible
├── ScoreComponent.cs         — record: Name, Earned, Maximum, Status, Explanation
└── JobOpportunityScore.cs    — record: Score, IsEligible, Components, EarnedKnown, MaximumKnown,
                                 MatchedRequiredSkills, MissingRequiredSkills, MatchedPreferredSkills,
                                 MissingPreferredSkills, Warnings

Application/Scoring (lógica pura, sem I/O, sem IA, sem Infrastructure)
├── IJobOpportunityScorer.cs      — contrato: Score(JobOpportunityAnalysis, CandidateProfile)
├── JobOpportunityScorer.cs       — motor principal (orquestra os 8 componentes + renormalização + penalidade + clamp + rounding)
├── ScoringOptions.cs             — pesos e frações, fortemente tipados, com defaults documentados
├── ScoringOptionsValidator.cs    — IValidateOptions<ScoringOptions>, fail-fast
├── SkillNormalizer.cs            — aliases skill-a-skill (ex: Postgres↔PostgreSQL)
├── StackFamilyNormalizer.cs      — agrupamento por família tecnológica (ex: C#/ASP.NET Core → .NET)
├── RoleMatcher.cs                — similaridade de cargo via tokenização + Jaccard
└── SeniorityMatcher.cs           — distância de senioridade via rank explícito
```

`JobOpportunityScorer` não conhece OllamaSharp, EF Core, LinkedIn MCP ou Telegram — depende
apenas de `JobFinder.Domain`. Registrado via `AddJobScoring(configuration)` em
`JobFinder.Application/DependencyInjection/ServiceCollectionExtensions.cs`, não integrado ao
Worker/discovery (fora de escopo desta fase).

Nenhum pacote NuGet novo foi adicionado — toda a implementação usa BCL puro
(`Microsoft.Extensions.Options` já era referenciado pela Application desde a Fase 3/4).

## 2. Fórmula

```text
1. Cada um dos 8 componentes é calculado independentemente (0..peso máximo), usando
   somente campos estruturados de JobOpportunityAnalysis + CandidateProfile
   (NUNCA PotentialMismatches, que é texto livre da IA).
2. Componentes com Status=Unknown (vaga sem evidência) ou NotApplicable (lista vazia,
   sem requisito real) saem do denominador: EarnedKnown/MaximumKnown somam apenas os
   componentes "conhecidos" (Matched/Partial/Missing/Incompatible).
3. NormalizedScore = MaximumKnown == 0 ? 0 : (EarnedKnown / MaximumKnown) * 100
4. Se a stack principal for conhecida e não corresponder a nenhuma skill do perfil:
   NormalizedScore -= IncompatibleStackPenalty (padrão 15) — aplicado DEPOIS da
   renormalização, conforme especificado.
5. Score final = Math.Clamp(NormalizedScore, 0, 100), arredondado com
   MidpointRounding.AwayFromZero para int.
```

Internamente todo o cálculo usa `decimal` (nunca `double`/`float`) para evitar erros de
arredondamento binário; só o resultado público `Score` é `int`.

## 3. Pesos (baseline, validados para somar 100)

| Componente | Peso máximo |
|---|---:|
| Role | 15 |
| Primary Stack | 20 |
| Seniority | 15 |
| Experience | 10 |
| Required Skills | 20 |
| Preferred Skills | 5 |
| Brazil Eligibility | 10 |
| Work Mode | 5 |
| **Total** | **100** |

`ScoringOptionsValidator` (via `IValidateOptions<ScoringOptions>`) garante fail-fast: soma
dos 8 pesos = 100, nenhum peso negativo, `IncompatibleStackPenalty` em [0,100], e todas as
~17 frações internas (tiers de skill/stack, distância de senioridade, shortfall de
experiência, modalidade de trabalho) em [0,1].

## 4. Unknown — como sai do denominador

Cada componente calcula seu próprio `Status`. Quando a vaga não fornece evidência para um
campo escalar (`Role=null`, `Seniority=Unknown`, `PrimaryStack=null`,
`MinimumYearsExperience=null`, `WorkMode=Unknown`, `BrazilEligibility=Unknown`), o
componente correspondente recebe `Status=Unknown`, `Earned=0`. Quando a vaga declara
explicitamente uma lista vazia (`RequiredSkills=[]` ou `PreferredSkills=[]`), o componente
recebe `Status=NotApplicable`, `Earned=0`. Em ambos os casos, o `Maximum` configurado
continua exposto no breakdown (para exibição futura), mas é **excluído** da soma usada no
denominador da renormalização (`EarnedKnown`/`MaximumKnown`). Isso garante que "não sei"
nunca vira prêmio nem punição — testado explicitamente (`Score_UnknownSeniority_...`,
`Score_EmptyPreferredSkills_...`, `Score_EmptyRequiredSkills_...`).

## 5. Matching — como cada componente é calculado

- **Role** (15): se `Role=null` → `Unknown`. Caso contrário, `RoleMatcher.BestSimilarity`
  tokeniza o cargo da vaga e cada cargo-alvo do perfil (separando por espaço/hífen/barra/
  vírgula/ponto), aplica um pequeno alias de sinônimos (`engineer→developer`,
  `desenvolvedor→developer` etc.) e calcula a similaridade de Jaccard (interseção/união de
  tokens), tomando o melhor resultado entre todos os cargos-alvo. `Earned = Peso *
  melhorSimilaridade`. `Matched` se similaridade ≥ 0,999; `Partial` se > 0; `Missing` se 0.
- **Primary Stack** (20): se `PrimaryStack=null` → `Unknown`. Caso contrário,
  `StackFamilyNormalizer.ToFamily` mapeia o valor para uma família (`.NET`, `Java`,
  `Node.js`, `Python`, `Go`, ou o próprio valor se não reconhecido) e procura essa família
  entre as skills do perfil (Strong → Experienced → Familiar, nessa ordem de prioridade).
  Encontrado em Strong → `Matched` (100% do peso); em Experienced → `Partial` (85%); em
  Familiar → `Partial` (60%); não encontrado → `Incompatible` (0%) + aciona a penalidade
  global (ver seção 3).
- **Seniority** (15): se `Seniority=Unknown` → `Unknown`. Caso contrário,
  `SeniorityMatcher.Distance` calcula a menor distância absoluta (via rank explícito
  Intern=0..Lead=6, não o ordinal do enum) entre a senioridade da vaga e qualquer
  senioridade-alvo do perfil. Distância 0 → 100% (`Matched`); 1 → 60% (`Partial`); 2 → 30%
  (`Partial`); ≥3 → 0% (`Missing`).
- **Experience** (10): se `MinimumYearsExperience=null` → `Unknown`. Se
  `candidato >= exigido` → 100% (`Matched`). Senão, calcula o "shortfall" (quanto falta):
  ≤1 ano → 70% (`Partial`); >1 e ≤2 → 40% (`Partial`); >2 → 0% (`Missing`).
- **Required Skills** (20): se lista vazia → `NotApplicable`. Senão, para cada skill
  exigida, procura correspondência exata/canônica (via `SkillNormalizer`) nas skills do
  perfil: Strong → 100%, Experienced → 85%, Familiar → 60%, sem match → 0%. `Earned = Peso
  * média das frações`. `Matched` se nada faltou; `Partial` se parte matched; `Missing` se
  nada matched.
- **Preferred Skills** (5): mesmo princípio, mas Strong=100%, Experienced=100%,
  Familiar=75%, sem match=0%. Lista vazia → `NotApplicable` (nunca penaliza).
- **Brazil Eligibility** (10): `Yes` → 100% (`Matched`); `Unknown` → `Unknown` (neutro);
  `No` → 0% (`Incompatible`) **e** marca a vaga como `IsEligible=false` (hard eligibility).
- **Work Mode** (5): se `WorkMode=Unknown` → `Unknown`. Se o perfil **não** tem
  `RemotePreferred=true`, qualquer modalidade informada recebe 100% (`Matched`) — decisão
  documentada na seção 6 (limitação do schema atual do profile). Se
  `RemotePreferred=true`: `Remote` → 100% (`Matched`); `Hybrid` → 60% (`Partial`);
  `Onsite` → 20% (`Partial`, nunca inelegível).

## 6. Aliases implementados

**`SkillNormalizer`** (matching skill-a-skill, preserva identidade individual da
tecnologia): `postgres→postgresql`, `k8s→kubernetes`, `dotnet→.net`, `.net core→.net`.
Nunca faz stripping de pontuação — por isso `C`, `C++` e `C#` nunca colidem (testado
explicitamente).

**`StackFamilyNormalizer`** (agrupamento por família, usado só para `PrimaryStack`):
`c#`/`csharp`/`.net`/`dotnet`/`.net core`/`asp.net`/`asp.net core` → `.NET`;
`java`/`spring`/`spring boot` → `Java`; `node`/`node.js`/`nodejs`/`nestjs`/`express` →
`Node.js`; `python`/`django`/`fastapi` → `Python`; `go`/`golang` → `Go`. Não é uma lista
fechada: valores não reconhecidos (`PHP`, `Ruby`, `Kotlin`) são comparados literalmente,
continuando a funcionar sem entrada explícita no dicionário.

**`RoleMatcher`** (sinônimos de cargo): `engineer`/`engineering`→`developer`,
`desenvolvedor(a)`/`programador(a)`→`developer`, `back-end`→`backend`,
`front-end`→`frontend`.

## 7. Hard eligibility (`IsEligible=false`)

Exatamente duas condições tornam a vaga inelegível, independente do score numérico:

1. `IsJobOpportunity == false` (também força `Score=0` e não calcula nenhum componente).
2. `BrazilEligibility == BrazilEligibility.No` (exclusão explícita e confirmada de
   candidatos baseados no Brasil).

`BrazilEligibility.Unknown` nunca torna a vaga inelegível — apenas neutraliza o componente
correspondente.

## 8. Decisão documentada: `CandidatePreferences.RemotePreferred=false`

O `CandidateProfile` atual só expõe um booleano (`RemotePreferred`), sem uma matriz de
preferências completa (ex: "aceito híbrido, não aceito presencial"). Sem alterar o schema
do profile (fora de escopo desta fase, conforme instruído), a decisão tomada foi: quando
`RemotePreferred=false`, o componente `Work Mode` concede 100% para qualquer modalidade
informada (o candidato não declarou uma restrição a violar). Quando `RemotePreferred=true`,
aplicam-se as frações Remote/Hybrid/Onsite descritas na seção 5. Documentado aqui conforme
instruído — nenhuma mudança estrutural foi feita no `CandidateProfile`.

## 9. Testes

- **Baseline confirmado antes de qualquer mudança:** 165/165 passando.
- **Novos testes adicionados:** 80, distribuídos em:
  - `SkillNormalizerTests` (aliases, C/C++/C# não colidem).
  - `StackFamilyNormalizerTests` (mapeamento de família, infra isolada nunca é família).
  - `RoleMatcherTests` (sinônimos, melhor entre múltiplos alvos, sem correspondência).
  - `SeniorityMatcherTests` (distância exata/adjacente/distante, múltiplos alvos, Unknown).
  - `ScoringOptionsValidatorTests` (soma de pesos, peso negativo, penalidade fora de faixa, fração fora de [0,1]).
  - `JobOpportunityScorerTests` (determinismo em 100 execuções, vaga quase perfeita, 1-2
    skills faltando, stack incompatível + penalidade + warning, senioridade acima com
    crédito parcial, experiência nos 5 cenários de shortfall, Brazil eligibility nos 3
    estados, work mode nos 4 estados + preferência ausente, renormalização de Unknown,
    non-job com Score=0, aliases via scorer, C++ nunca casa com C#, preferred/required
    vazios não penalizam, soma do breakdown bate com EarnedKnown/MaximumKnown, fórmula
    final bate exatamente com/sem penalidade, PotentialMismatches não altera o score,
    clamp nunca fica negativo, argumentos nulos lançam exceção).
- **Total:** 165 + 80 = **245/245 passando** (`dotnet test`).

## 10. Smoke test (3 casos sintéticos)

Harness temporário (`JobOpportunityScorer` instanciado diretamente, sem DI/Ollama/discovery
— não requer inferência real do Gemma), descartado após o uso.

### Caso 1 — Vaga .NET quase perfeita

`Score = 94`, `IsEligible = true`. Breakdown: Role 10/15 (parcial — "Backend .NET
Developer" vs melhor alvo ".NET Developer"/"Backend Developer"), Primary Stack 20/20
(Matched, Strong), Seniority 15/15 (Matched), Experience 10/10 (Matched), Required Skills
19/20 (6/6 encontrados — 5 Strong + 1 Experienced), Preferred Skills 5/5 (Matched, 2/2),
Brazil Eligibility 10/10 (Matched), Work Mode 5/5 (Matched, Remote). Nenhum warning.

### Caso 2 — Vaga .NET boa, faltando Terraform/RabbitMQ

`Score = 81`, `IsEligible = true`. Role 15/15 (Matched), Primary Stack 20/20 (Matched),
Seniority 15/15 (Matched), Experience 7/10 (Partial — faltam 1 ano), Required Skills
12,83/20 (Partial — 4/6, Terraform e RabbitMQ ausentes), Preferred Skills 0/5 (Missing,
GraphQL não está no perfil), Brazil Eligibility **fora do denominador** (Unknown — vaga não
declarou), Work Mode 3/5 (Partial, Hybrid). `MissingRequiredSkills = [Terraform,
RabbitMQ]`. Confirma a filosofia do projeto: faltar 1-2 tecnologias não destrói um bom match.

### Caso 3 — Vaga Java incompatível

`Score = 8`, `IsEligible = false`. Primary Stack 0/20 (`Incompatible` — Java não
corresponde a nenhuma skill do perfil, focado em .NET), penalidade de 15 pontos aplicada
(warning explícito), Brazil Eligibility 0/10 (`Incompatible` — vaga exclui Brasil
explicitamente → `IsEligible=false`), Experience 0/10 (Missing — faltam 3 anos), Seniority
9/15 (Partial — Senior vs alvo Mid, distância 1), Role 7,5/15 (Partial). Apesar de "Kafka"
coincidentemente estar nas skills do candidato (Experienced) e na vaga, isso não foi
suficiente para reverter a forte incompatibilidade de stack/localização.

### Ordenação confirmada

```text
Caso 1 (94) > Caso 2 (81) > Caso 3 (8)  →  True
```

## 11. Build final

```text
dotnet restore   → OK
dotnet build --no-restore   → 0 Aviso(s) / 0 Erro(s)
dotnet test --no-build      → 245/245 aprovados
```

## 12. Dívida técnica / limitações reais restantes

- `CandidatePreferences.RemotePreferred` é um booleano simples; não há preferência
  granular por modalidade (ex: "aceito híbrido mas não presencial"). A decisão tomada (ver
  seção 8) é razoável mas é uma interpretação, não um requisito explícito do profile atual.
- `RoleMatcher` usa tokenização + Jaccard + um pequeno alias — não é NLP semântico; cargos
  com fraseologia muito diferente da lista de aliases (ex: sinônimos além de
  engineer/developer/desenvolvedor) podem receber similaridade menor do que um humano
  daria. Documentado como decisão deliberada (evitar fuzzy matching genérico "absurdo").
  Todos os testes atuais foram calculados analiticamente e bateram com a implementação;
  novos cargos ainda não testados podem revelar a necessidade de mais aliases no futuro.
- `StackFamilyNormalizer`/`SkillNormalizer` são pequenos e explícitos por design (não uma
  ontologia); tecnologias fora da lista funcionam por comparação literal, mas variações de
  escrita não previstas (ex: "Node JS" com espaço) não são normalizadas.
- O Scoring Engine não está integrado ao discovery pipeline nem persistido — isso é
  responsabilidade de uma fase futura de orquestração, fora do escopo definido para a Fase 5.
