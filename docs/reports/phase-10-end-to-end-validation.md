# Fase 10 — Fechamento e validação end-to-end controlada

## 1. Fechamento da Fase 9

`dotnet restore`, `dotnet build --no-restore` e `dotnet test --no-build` foram executados
antes dos smokes: 0 warnings, 0 erros, 347/347 testes.

## 2. Ambiente

- Ollama local: disponível; endpoint `/api/tags` retornou HTTP 200.
- Modelo requerido: `gemma4:e2b-it-qat` disponível localmente.
- LinkedIn MCP: porta configurada `127.0.0.1:8080` acessível.
- Telegram: BotToken não configurado; nenhum smoke Telegram foi executado.
- Banco de smoke: SQLite criado no diretório do artefato compilado, não no banco principal.

## 3. Smoke A — Ollama real

**SMOKE REAL.** Harness temporário usou `IJobOpportunityAnalyzer`, profile real e uma
oportunidade curta .NET. Resultado: 5,2–14,9 s; `IsJobOpportunity=true`,
`Role=Backend Developer`, `PrimaryStack=.NET`, `WorkMode=Remote`, senioridade `Unknown` e
anos `null`, ambos corretos por ausência de evidência. Modelo, `think=false`, temperatura 0
e contexto 4096 foram preservados.

## 4. Smoke B — LinkedIn Discovery real

**SMOKE REAL.** Uma busca de Posts e uma de Jobs, ambas com `max_pages=1` e termo
`.NET backend developer`, retornaram 3 posts e 1 vaga normalizada em 16,4 s.

## 5. Smoke C — Pipeline sem Telegram

**SMOKE REAL, controlado.** Worker executado com Telegram desabilitado, máximo de uma
notificação e somente as duas queries anteriores, usando override local para o caminho do
profile. Discovery recebeu 3 posts/1 job; pela política de idade, 2 foram rejeitados. Em
duas execuções no DB de smoke houve 2 novos e depois 1 novo/1 existente, confirmando dedup.

O pipeline selecionou duas pendências e chamou Ollama sequencialmente: uma foi classificada
como vaga (7,25 s) e uma como não-vaga (4,28 s). Não houve Telegram por configuração.
O output do processo não expôs token, perfil completo ou texto de vaga.

## 6. Smoke D — Telegram

**NOT TESTED.** BotToken indisponível no ambiente. Nenhuma mensagem foi enviada.

## 7. Smoke E — End-to-end completo

**NOT TESTED.** Depende do Smoke D e de credencial Telegram. O fluxo foi validado até
análise com Telegram desabilitado.

## 8. Smoke F — Idempotência

**PARCIAL, SMOKE REAL.** A segunda discovery detectou um registro existente em vez de criar
duplicata. Idempotência de envio não pôde ser observada sem token; permanece coberta pelos
testes unitários da Fase 8.

## 9. Bugs encontrados e correções

1. `IWebEnrichmentService` não era registrado pelo Worker, impedindo resolver o pipeline.
   Corrigido com `AddWebEnrichment(builder.Configuration)` em `Program.cs`.
2. SQLite não suporta `ORDER BY DateTimeOffset` na query de pendências. A query agora ordena
   apenas por `Id`; a ordenação de negócio permanece no pipeline após o score. Foi criado
   teste SQLite que valida o filtro de pendências.

## 10. Performance

- Ollama isolado: 5,2–14,9 s.
- Discovery de 1 página Post + 1 página Job: 16,4 s.
- Análises observadas no pipeline: 7,25 s e 4,28 s.

## 11. Lifecycle

Observados: `Discovered` como estado inicial e deduplicação por fingerprint. `Notified`,
`Saved`, `Ignored` e `Applied` não foram alterados neste smoke. A seleção exclui `Ignored`,
`Applied` e registros com `NotifiedAt`.

## 12. Persistência de analysis/score

**Necessária agora: NÃO.** O smoke foi pequeno e a reanálise de pendências ainda não causou
problema operacional. Ela deve ser reconsiderada antes de agendar batches frequentes.

## 13. Batch limit

**MaxOpportunitiesPerRun: recomendado para próxima fase.** O pipeline analisa todas as
pendências antes de aplicar `MaxNotificationsPerRun`; o smoke tinha somente duas pendências,
mas um banco histórico grande pode provocar custo desnecessário de Ollama.

## 14. Testes

- Baseline: 347/347.
- Novo teste SQLite de pendências: 1.
- Total final: 348/348.

## 15. Build final

Após as correções: build 0 warnings / 0 errors e 348/348 testes passando.

## 16. Dívida técnica

- Para execução diretamente do artefato compilado, `CandidateProfile:Path` relativo deve ser
  substituído por configuração externa/absoluta apropriada ao deploy; o smoke usou override.
- Telegram real e idempotência pós-envio aguardam credencial disponível.

## 17. Próxima fase recomendada

Definir e implementar um limite configurável de oportunidades processadas por execução antes
de introduzir scheduler, preservando prioridade e idempotência.
