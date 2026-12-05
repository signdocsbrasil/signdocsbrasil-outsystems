# Changelog

Todas as mudanças relevantes deste projeto. Formato baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/); versões seguem [SemVer](https://semver.org/lang/pt-BR/).

## [0.1.0] - 2026-12-05

### Adicionado
- Biblioteca externa do ODC `SignDocsBrasilExternal` (interface `ISignDocsBrasil`, SDK `OutSystems.ExternalLibraries.SDK` 1.7.0, alvo .NET 10 com fallback .NET 8 só para testes locais).
- Ações: `GetAccessToken`, `CreateSigningSession`, `GetSigningSessionStatus`, `CancelSigningSession`, `ResendSigningInvite`, `CreateEnvelope`, `AddEnvelopeSigner`, `GetEnvelope`, `CancelEnvelope`, `GetCombinedDocument`, `DownloadSignedDocument`, `VerifyWebhookSignature`.
- Estrutura `Outcome` padronizada (sem exceções para erros de API/rede).
- Cache estático *best-effort* de token, retentativas em 429/502/503/504 dentro do limite de 95 s do ODC, `X-Idempotency-Key` em todas as criações, `User-Agent` explícito em todas as requisições, download de URLs pré-assinadas sem `Authorization`.
- `build.sh` (testes, `dotnet publish -r linux-x64`, ZIP para o ODC Portal), 48 testes xUnit offline e teste opcional contra HML.
- `ODC-STUDIO-GUIDE.md` (biblioteca "SignDocs Brasil", app de demonstração com webhook, submissão ao Forge) e `FORGE-LISTING.md`.
