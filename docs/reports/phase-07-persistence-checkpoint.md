# Fase 7 — Checkpoint de persistência para Telegram

## Escopo

Recuperar com segurança a alteração parcial deixada na preparação da integração Telegram:
expor o identificador persistido da oportunidade e oferecer operações mínimas para callbacks
e para registrar uma entrega. Não foi implementado um fluxo Telegram completo, porque os
requisitos originais dessa parte não estão presentes no handoff.

## Estado inicial encontrado

- O diretório de trabalho não contém metadados Git; `git status` e `git diff` não podem ser
  executados nele.
- `Telegram.Bot` já estava referenciado no projeto de Infrastructure.
- `PersistedJobOpportunity.Id` e `IJobOpportunityRepository.FindByIdAsync` já tinham sido
  parcialmente adicionados.
- `EfJobOpportunityRepository` tinha uma edição interrompida: a assinatura de `AddAsync`
  havia desaparecido, deixando um bloco solto e impedindo a compilação.
- O schema EF já continha `Id`, `Status` e `NotifiedAt`; nenhuma migration era necessária.

## Packages

- Nenhum pacote foi adicionado ou removido neste checkpoint.
- `Telegram.Bot` permanece em `JobFinder.Infrastructure`, versão `22.10.2.1`.

## Arquitetura e persistência

- `PersistedJobOpportunity.Id` é preenchido ao converter a entidade EF para o contrato da
  Application. O identificador já era criado pelo banco/repositório para novos registros.
- `FindByIdAsync` consulta por esse identificador sem rastreamento.
- Foram incluídos dois comandos mínimos no repositório da Application:
  `UpdateStatusAsync` e `MarkNotifiedAsync`.
- `MarkNotifiedAsync` é idempotente para o timestamp: preserva o primeiro `NotifiedAt`, marca
  o status como `Notified` e atualiza `UpdatedAt`.
- `UpdateStatusAsync` permite que um callback futuro altere somente o status, sem recriar a
  oportunidade.

## Telegram e segurança

- Não há cliente, polling, envio de mensagens ou token configurado neste checkpoint.
- Nenhum segredo foi incluído em código ou configuração versionada.
- A integração futura deve continuar usando `AllowedUserId` configurável e validar callbacks
  antes de alterar o repositório.

## Testes

- O baseline histórico indicado pelo handoff era 321 testes.
- Foi adicionado um teste de integração SQLite real que cobre `Id`, busca por Id,
  `MarkNotifiedAsync` e `UpdateStatusAsync`.
- Resultado final: **322/322 passando**.

## Build final

`dotnet test tests/JobFinder.UnitTests/JobFinder.UnitTests.csproj --no-restore -v minimal`
foi executado com sucesso: 0 falhas, 322 aprovados.

## Arquivos principais alterados

- `src/JobFinder.Application/Persistence/PersistedJobOpportunity.cs`
- `src/JobFinder.Application/Persistence/IJobOpportunityRepository.cs`
- `src/JobFinder.Infrastructure/Persistence/EfJobOpportunityRepository.cs`
- `src/JobFinder.Infrastructure/Persistence/Mapping/JobOpportunityEntityMapper.cs`
- `tests/JobFinder.UnitTests/Persistence/EfJobOpportunityRepositoryTests.cs`

## Dívida técnica / próxima fase sugerida

Implementar a camada Telegram de modo incremental: Options com `Enabled`, `BotToken` e
`AllowedUserId`; um adapter de SDK isolado na Infrastructure; validação de mensagens/callbacks;
e uma orquestração explícita que envie somente oportunidades ainda não notificadas. Esse
trabalho deve ser definido antes de integrar polling ou envio automático ao Worker.
