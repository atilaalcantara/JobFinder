# Checkpoint de configuração local

## Auditoria de configuração encontrada

| Seção | Consumidor |
|---|---|
| `Logging` | Host .NET |
| `LinkedInMcp` | `LinkedInMcpOptions` |
| `ConnectionStrings:JobFinder` | EF Core / repositório |
| `CandidateProfile` | `CandidateProfileOptions` |
| `Discovery` | `DiscoveryOptions` |
| `AI:Ollama` | `OllamaOptions` |
| `WebEnrichment` | `WebEnrichmentOptions` |
| `Processing` | `ProcessingOptions` e Worker |
| `Scoring` | `ScoringOptions` |
| `Telegram` | `TelegramOptions` |
| `RunDiscoveryOnStartup` | Worker legado/manual |

## Divisão final

- `appsettings.json`: todos os defaults não sensíveis, incluindo endpoints locais já usados,
  timeouts, discovery, processing e os valores públicos do scoring. `Telegram.Enabled=false`
  por padrão e nenhum identificador pessoal ou token.
- `appsettings.Development.json`: somente `Telegram.Enabled=true` e
  `Processing.RunOnStartup=false`, para permitir o teste manual de `/start` sem iniciar o
  pipeline.
- User Secrets (Development): `Telegram:BotToken` e `Telegram:AllowedUserId`.
- Produção/Docker: `Telegram__BotToken`, `Telegram__AllowedUserId` e, se necessário,
  `Telegram__Enabled`; variáveis de ambiente mantêm prioridade sobre User Secrets.

## User Secrets

O Worker já possui `UserSecretsId` não sensível. `Host.CreateApplicationBuilder(args)` usa o
pipeline nativo em Development e carrega User Secrets automaticamente; nenhum provider
duplicado foi adicionado.

O caminho relativo `CandidateProfile:Path=../../config/profile.json` funciona para o comando
solicitado `dotnet run --project src/JobFinder.Worker`, cujo content root é o diretório do
projeto Worker. Não foram inseridos caminhos pessoais absolutos.

## Segurança

Nenhum token ou `AllowedUserId` real está em arquivos versionados, testes, logs, README ou
este relatório. Telegram segue desabilitado no default de produção.

## Verificação

- JSON dos dois appsettings: válido.
- Build: 0 warnings / 0 errors.
- Tests: 349/349 passando.
- Nenhum serviço externo foi iniciado nesta tarefa.
