# Checkpoint — .NET User Secrets para Telegram

## Configuração

O Worker já usa `Host.CreateApplicationBuilder(args)`, cujo pipeline padrão em Development
carrega `appsettings.json`, `appsettings.Development.json`, User Secrets e, por último,
variáveis de ambiente. Portanto não foi necessário adicionar um provider manual ou duplicar
o carregamento de secrets.

O projeto Worker já possuía um `UserSecretsId` não sensível. Nenhum novo ID foi criado.

## Uso local

Defina a chave local sem colocá-la no repositório:

```bash
dotnet user-secrets set "Telegram:BotToken" "<YOUR_TOKEN>" --project src/JobFinder.Worker
```

O contrato permanece `Telegram:Enabled`, `Telegram:AllowedUserId` e
`Telegram:BotToken`. Em Docker e produção, `Telegram__BotToken` continua suportado e, por
ser uma variável de ambiente carregada depois, substitui o valor de User Secrets.

`Telegram.Enabled` continua `false` em `appsettings.json`; token ausente é válido nesse
estado e obrigatório quando o canal é habilitado.

## Alterações

- README: seção curta com comandos seguros de User Secrets e a distinção entre desenvolvimento
  local e produção.
- Teste de configuração: binding de `TelegramOptions`, validação e precedência de um provider
  posterior (equivalente a variável de ambiente) sobre um valor de secret.

## Segurança

Nenhum token real foi lido, exibido, armazenado em código, appsettings, testes, README ou
este relatório.

## Verificação final

- `dotnet restore`: sucesso.
- `dotnet build --no-restore`: 0 warnings, 0 errors.
- `dotnet test --no-build`: 349/349 passando.
