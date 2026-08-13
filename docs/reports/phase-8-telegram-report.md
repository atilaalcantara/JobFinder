# Fase 8 — Telegram single-user

## Escopo

Implementar a capacidade Telegram isolada: envio de uma oportunidade persistida, callbacks
para salvar/descartar, polling opcional e proteção single-user. O discovery não foi ligado
automaticamente ao Telegram.

## Estado inicial

- Baseline encontrado: 322 testes passando.
- `Telegram.Bot` já estava referenciado, mas não havia código Telegram, token, polling ou
  notificação implementados.
- O checkpoint de persistência da Fase 7 já expunha `Id`, `FindByIdAsync`,
  `UpdateStatusAsync` e `MarkNotifiedAsync`.

## Packages

- `Telegram.Bot` 22.10.2.1, já presente em `JobFinder.Infrastructure`.
- Nenhum pacote foi adicionado ou removido.

## Arquitetura

- Application: `IJobOpportunityNotifier`, que recebe uma oportunidade persistida e não
  conhece o SDK.
- Infrastructure: Options, autorização, parser de callback, formatter HTML, gateway interno,
  notifier, handler de callbacks e receiver como `BackgroundService`.
- Tipos do SDK (`ITelegramBotClient`, `Update`, markup e polling) ficaram somente na
  Infrastructure.

## Configuração

`Telegram` em `appsettings.json` contém apenas:

```json
{ "Enabled": false, "AllowedUserId": 1457165585 }
```

`BotToken` é obtido de configuração externa (por exemplo, `Telegram__BotToken` ou user
secrets). Quando desabilitado, pode estar ausente. Quando habilitado, startup valida token
não vazio e `AllowedUserId > 0`, sem chamar a API.

## Autorização

`TelegramAuthorization` centraliza a comparação estrita do ID numérico com
`AllowedUserId`. Username não é usado. Callback não autorizado retorna antes de qualquer
acesso ao repositório; mensagens `/start` não autorizadas são ignoradas.

## Notificação

- `TelegramJobOpportunityNotifier` não recalcula análise, score ou enrichment.
- A mensagem usa apenas campos existentes: cargo, empresa, localização, publicação e URL.
- Texto externo é HTML-escaped; a mensagem é truncada deterministicamente a 3.500 caracteres.
- O teclado inline usa `Salvar` e `Descartar`.
- Ordem de entrega: `SendMessage` confirmado → `MarkNotifiedAsync` → `SaveChangesAsync`.
  Portanto, uma falha de envio não marca a oportunidade.

## Callbacks

- Formato validado: `job:save:<guid-n>` ou `job:ignore:<guid-n>`.
- O parser rejeita valores nulos/vazios, prefixos e ações desconhecidos, GUID inválido e
  segmentos extras.
- `save` usa `OpportunityStatus.Saved`; `ignore`, `OpportunityStatus.Ignored`.
- A operação é idempotente: se o status já for o esperado, não há update/persistência extra.

## Persistência

Callbacks usam `FindByIdAsync` e, quando necessário, `UpdateStatusAsync`. Notificações usam
`MarkNotifiedAsync`, que preserva o primeiro `NotifiedAt` conforme a Fase 7.

## Segurança

- Nenhum token real foi inserido em código, configuração, testes ou relatório.
- Não há logging de Options ou token; o startup registra somente `Enabled` e `AllowedUserId`.
- Callback data é estritamente validado antes da consulta ao banco.
- Conteúdo externo é escapado antes do HTML Telegram.

## Testes

- Baseline: 322.
- Novos testes: 17 (Options, parser, formatter, envio, falha de envio, callback autorizado,
  callback repetido, não autorizado e inválido).
- Total final: **339/339 passando**.

## Smoke test real

Não executado: credencial Telegram não estava disponível no ambiente.

## Build final

- `dotnet restore`: sucesso.
- `dotnet build --no-restore`: 0 warnings, 0 errors.
- `dotnet test --no-build`: 339/339 passando.

## Arquivos principais alterados

- `src/JobFinder.Application/Notifications/IJobOpportunityNotifier.cs`
- `src/JobFinder.Infrastructure/Telegram/`
- `src/JobFinder.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs`
- `src/JobFinder.Worker/Program.cs`
- `src/JobFinder.Worker/appsettings.json`
- `tests/JobFinder.UnitTests/Telegram/TelegramTests.cs`

## Dívida técnica / limitações

Não há orquestração automática discovery → Telegram, por escopo. O receiver não remove o
teclado após um callback; o status persistido continua idempotente mesmo que o botão seja
pressionado novamente.

## Próxima fase sugerida

Definir explicitamente a orquestração de oportunidades (enrichment, análise, scoring,
persistência e critérios de envio) antes de conectar discovery ao notifier.
