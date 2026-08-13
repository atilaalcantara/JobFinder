# Fase 9 — Opportunity Processing Pipeline / Orquestração

## Estado inicial

- Baseline confirmado: 339/339 testes.
- Discovery já persistia oportunidades, mas não existia consulta de pendências nem composição
  das capacidades de enrichment, análise, scoring e Telegram.
- Análise, enrichment e score continuam não persistidos por design nesta fase.

## Arquitetura

Foram criados em `Application/Processing`:

- `IOpportunityProcessingPipeline` e `OpportunityProcessingPipeline`;
- `ProcessingOptions` e validator;
- `IJobNotificationPolicy` / `JobNotificationPolicy`;
- `IEnrichmentUrlSelector` / `EnrichmentUrlSelector`;
- `ProcessingRunResult`.

Também foi incluído `IJobNotificationAvailability` na Application, implementado pela
Infrastructure via configuração Telegram, para que o pipeline possa representar o canal
desativado sem depender de tipos do SDK.

## Pipeline

```text
Discovery existente
→ consulta pendentes no repositório
→ snapshot único do Candidate Profile
→ enrichment opcional e sequencial
→ análise IA sequencial
→ scoring determinístico
→ policy de notificação
→ ordenação global
→ Telegram (top N por envios bem-sucedidos)
```

O processamento é sequencial. Falhas de enrichment usam o conteúdo original; falhas de
análise, score ou notificação são isoladas por oportunidade e não interrompem o lote.
Cancelamento externo é propagado.

## Persistência e idempotência

Foi acrescentado `ListPendingForProcessingAsync`, implementado no EF com filtro SQL:
`NotifiedAt == null`, excluindo `Ignored` e `Applied`. `Saved` sem entrega permanece
processável, pois não é um encerramento e ainda pode não ter sido notificado.

O envio é delegado ao notifier existente, que faz `Send → MarkNotifiedAsync`. Assim, uma
nova execução não seleciona registros já entregues. Como análise e score não são persistidos,
pendências que não atingem envio podem ser reanalisadas em execuções futuras.

## Candidate Profile

`ICandidateProfileProvider.GetAsync` é chamado uma vez por execução e o mesmo snapshot é
reutilizado para todas as oportunidades do lote.

## Enrichment policy

- Posts: `ApplyUrl` externa tem preferência; na ausência dela, a primeira `ExternalUrl`
  externa é usada.
- URLs `linkedin.com`, inclusive perfis e vagas, são ignoradas.
- Jobs com descrição não vazia não são enriquecidos por padrão.
- Conteúdo válido enriquecido é anexado como contexto adicional de análise, sem sobrescrever
  IDs, URLs, fonte ou outros dados determinísticos do discovery.

## Notification policy e ordenação

- `Processing:MinimumScore` (padrão 70): somente `IsEligible` e score maior ou igual ao
  limiar tornam a oportunidade candidata.
- `Processing:MaxNotificationsPerRun` (padrão 10) limita envios bem-sucedidos. Se uma
  notificação falhar, o próximo candidato é tentado.
- Ordem estável: score decrescente, `PublishedAt` mais recente, `FirstSeenAt` mais antigo e
  finalmente Id crescente.
- Se Telegram estiver desabilitado, candidatos não são enviados nem marcados; o resultado
  os contabiliza em `NotificationDisabled`.

## Worker

`Processing:RunOnStartup` foi adicionado e é `false` por padrão. Quando habilitado, executa
um único pipeline; não foi criado scheduler, cron ou loop periódico.

## Testes

- Novos testes: 8 (policy de envio, limites de opções e seleção de URL de enrichment).
- Total final: **347/347 passando**.

## Build final

`dotnet restore`, `dotnet build --no-restore` e `dotnet test --no-build` concluíram com
0 warnings, 0 errors e 347/347 testes passando ao fechamento da fase.

## Limitações / próxima fase

Não foi feito smoke com MCP/Ollama reais nem Telegram, pois a execução poderia chamar
serviços externos e não há credencial Telegram disponível. A próxima fase pode validar um
run controlado e decidir persistência de análise/score caso reprocessamento de pendências se
torne indesejável.
