# SignDocs Brasil para OutSystems (ODC)

*English: OutSystems Developer Cloud (ODC) integration for the SignDocs Brasil e-signature API: a C# external library plus a step-by-step guide to build the "SignDocs Brasil" Forge library.*

Versão 0.1.0 · Licença MIT · API: <https://docs.signdocs.com.br>

Este repositório contém a integração da API de assinatura eletrônica SignDocs Brasil com o **OutSystems Developer Cloud (ODC)**:

| Item | O que é |
|---|---|
| `src/SignDocsBrasilExternal/` | **Biblioteca externa do ODC** em C# (SDK oficial `OutSystems.ExternalLibraries.SDK` 1.7.0). É o pacote ZIP que você envia no ODC Portal. |
| `tests/SignDocsBrasilExternal.Tests/` | Testes xUnit com `HttpMessageHandler` falso (fluxo de token, idempotência, mapeamento de erros, download sem `Authorization`, vetores de webhook calculados com o algoritmo do SDK Python) e um teste opcional contra HML. |
| `build.sh` | Testa, publica (`dotnet publish -c Release -r linux-x64 --self-contained false`) e gera o ZIP no formato que o ODC espera. |
| [`ODC-STUDIO-GUIDE.md`](ODC-STUDIO-GUIDE.md) | Passo a passo para montar no ODC Studio a biblioteca **"SignDocs Brasil"** (o wrapper que lê credenciais de Settings), o endpoint de webhook, o app de demonstração e a submissão ao Forge. |
| [`FORGE-LISTING.md`](FORGE-LISTING.md) | Rascunho do texto do anúncio no Forge (pt-BR e inglês). |

> **Por que dois artefatos?** Uma biblioteca do ODC (o que vai para o Forge como "SignDocs Brasil") só pode ser montada no ODC Studio, que é um aplicativo desktop. Aqui produzimos e testamos a parte em C# (a biblioteca externa) e documentamos exatamente como montar o resto.

## Ações expostas

Todas recebem `ClientId`, `ClientSecret` e `Environment` (`hml` ou `prod`) em cada chamada, porque bibliotecas externas do ODC não guardam estado nem leem Settings ([boas práticas: *Statelessness*](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=b80a6b0e-69be-435d-85bc-29c194c28126)). A biblioteca "SignDocs Brasil" do guia esconde isso lendo Settings secretos.

| Ação | API |
|---|---|
| `GetAccessToken` | `POST /oauth2/token` (diagnóstico; nunca devolve o token, só escopo e validade) |
| `CreateSigningSession` | `POST /v1/signing-sessions` (Assinatura Expressa, 1 signatário, documento inline) |
| `GetSigningSessionStatus` | `GET /v1/signing-sessions/{id}/status` |
| `CancelSigningSession` | `POST /v1/signing-sessions/{id}/cancel` |
| `ResendSigningInvite` | `POST /v1/signing-sessions/{id}/resend-invite` |
| `CreateEnvelope` | `POST /v1/envelopes` (vários signatários, PARALLEL ou SEQUENTIAL) |
| `AddEnvelopeSigner` | `POST /v1/envelopes/{id}/sessions` |
| `GetEnvelope` | `GET /v1/envelopes/{id}` |
| `CancelEnvelope` | `POST /v1/envelopes/{id}/cancel` |
| `GetCombinedDocument` | `POST /v1/envelopes/{id}/combined-stamp` + download do PDF (Binary Data) |
| `DownloadSignedDocument` | `GET /v1/transactions/{id}/download` (ou uma URL pré-assinada) + download **sem** `Authorization` |
| `VerifyWebhookSignature` | Verificação local de `X-SignDocs-Signature` / `X-SignDocs-Timestamp` (HMAC-SHA256 de `"{timestamp}.{corpo}"`, tolerância 300 s) |

Nomes das ações: verbo + substantivo em PascalCase, sem prefixo, como nos [templates oficiais do SDK](https://github.com/OutSystems/OutSystems.ExternalLibraries.SDK-templates) (`Parse`, `Validate`...). No ODC as ações já aparecem agrupadas sob o nome da biblioteca, então o prefixo `SignDocsBrasil` fica no nome da biblioteca (`SignDocsBrasilExternal`), da interface (`ISignDocsBrasil`) e do asset no Forge ("SignDocs Brasil").

### Resultado padronizado (`Outcome`)

Nenhuma ação lança exceção por erro da API ou de rede. Cada uma devolve `Outcome` (`Success`, `HttpStatus`, `ErrorCode`, `ErrorTitle`, `ErrorDetail`, `Retryable`, `RetryAfterSeconds`) e, num parâmetro de saída, a estrutura do resultado. `ErrorCode` é o `code` da API quando existe (ex.: `SIGNER_TURN`); senão `BAD_REQUEST`, `UNAUTHORIZED`, `FORBIDDEN`, `NOT_FOUND`, `CONFLICT`, `UNPROCESSABLE_ENTITY`, `RATE_LIMITED`, `SERVER_ERROR`, `SERVICE_UNAVAILABLE`, ou um erro do lado do cliente: `INVALID_INPUT`, `AUTH_FAILED`, `NETWORK_ERROR`, `TIMEOUT`, `INVALID_RESPONSE`, `PAYLOAD_TOO_LARGE`. Trate pelo `ErrorCode`, não pelo texto de `ErrorDetail`.

### Comportamento

- **Token**: `client_credentials` com `client_secret`; cache estático em memória, *best-effort*, chaveado pelo SHA-256 de ambiente + ClientId + ClientSecret (o segredo entra no hash para que um segredo errado ou rotacionado nunca reaproveite token antigo); renovado 30 s antes de expirar; um `401` com token do cache força uma renovação e uma nova tentativa. O ODC pode ou não reaproveitar o contexto entre chamadas, então nada depende do cache.
- **Retentativas**: em `429` (respeitando `Retry-After`), `502`, `503`, `504` e falhas de rede, até 3 tentativas, dentro de um orçamento total de 85 s (o limite do ODC por execução é 95 s). Se o `Retry-After` não couber no orçamento, a ação devolve `RATE_LIMITED` com `RetryAfterSeconds` na hora.
- **Idempotência**: as criações (`CreateSigningSession`, `CreateEnvelope`, `AddEnvelopeSigner`) e `ResendSigningInvite` sempre mandam `X-Idempotency-Key`. Se você não informar uma, é gerado um UUID por chamada (protege as retentativas internas). Para proteger as *suas* retentativas, passe uma chave estável que você guarda (ex.: por registro de negócio); em `AddEnvelopeSigner`, uma chave diferente por signatário.
- **Convite por e-mail**: a SignDocs só envia o e-mail de convite quando `OwnerEmail` está preenchido **e** é diferente do e-mail do signatário. Sem `OwnerEmail`, você entrega o link pelos seus próprios canais.
- **Documentos**: `Binary Data` (enviado em base64 pela biblioteca). A API aceita até 10 MB, mas o ODC limita entradas e saídas de código customizado a **5,5 MB no total** ([limites da plataforma](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=D940C32D-0409-4D49-B6FE-BB831E5EF12C)), então mantenha os documentos bem abaixo de 5 MB. Downloads acima de 5,5 MB voltam com `PAYLOAD_TOO_LARGE` e com `DownloadUrl` preenchida para o navegador baixar direto.
- **Prazos**: sessões de 5 a 1440 min; envelopes de 5 a 10080 min. Em envelopes `SEQUENTIAL`, a própria SignDocs adia o convite de cada signatário até chegar a vez dele.
- **Download**: URLs pré-assinadas (S3) são buscadas **sem** o cabeçalho `Authorization` (o S3 recusaria) e expiram em cerca de 1 hora.
- **User-Agent**: toda requisição (token, API e downloads pré-assinados) envia `User-Agent: signdocs-brasil-outsystems/0.1.0`. O WAF na frente da API recusa requisições sem User-Agent, e o `HttpClient` do .NET não envia nenhum por padrão.
- **Logs**: via `ILogger` injetado pelo ODC (aparecem no ODC Portal). Nunca registramos credenciais, tokens, `clientSecret` de signatário, documentos ou dados pessoais.

### ⚠ `Url`, `ClientSecret` e `SignerLink` são a credencial do signatário

`CreateSigningSession` e `AddEnvelopeSigner` devolvem `Url`, `ClientSecret` e `SignerLink` (`Url?cs=<ClientSecret>`, já pronto). **Quem tiver esse link age como o signatário naquela sessão.** É legítimo (e comum em OutSystems) abrir ou redirecionar o link para o **próprio usuário final logado**, que é o signatário. Nunca mostre esses valores a outra pessoa, não grave em log, não envie para o navegador de outro usuário, e não guarde em texto puro além do necessário. Para que a SignDocs entregue o link por e-mail, use `OwnerEmail`.

## Decisão: HTTP direto, sem depender do SDK .NET `SignDocsBrasil.Api`

Avaliamos o pacote NuGet oficial `SignDocsBrasil.Api` 2.4.0. Ele tem como alvo `net8.0` (compatível com `net10.0`) e só traz `Microsoft.Extensions.Logging.Abstractions` como dependência, então seria *possível* usá-lo. Optamos por chamar a API diretamente com `HttpClient` + `System.Text.Json` (que já vêm no .NET) porque:

1. **Contrato do ODC**: queremos devolver `Outcome` em vez de exceções, controlar cada retentativa dentro do limite de 95 s e buscar URLs pré-assinadas sem `Authorization`. O SDK tem política própria de retentativa (até 5 tentativas, até 30 s cada, em 429/500/503) que pode estourar o tempo de execução do ODC, e lança exceções tipadas.
2. **Carregamento isolado**: o ODC carrega a biblioteca como plugin isolado e desaconselha dependências que fazem suposições sobre carregamento de assemblies ([boas práticas: *Plugin execution context*](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=b80a6b0e-69be-435d-85bc-29c194c28126)). Menos dependências, menos risco de conflito de versão com o `Microsoft.Extensions.Logging` do próprio host.
3. **Escopo pequeno**: são 12 chamadas. O pacote final tem ~300 KB (sem `.pdb`), formado só pelo nosso assembly, o SDK da OutSystems e o `Microsoft.Extensions.Logging` que o template oficial usa.

O preço é manter o mapeamento de campos alinhado à especificação OpenAPI quando a API mudar.

## Como compilar e gerar o ZIP

Pré-requisito: **SDK do .NET 10**. O ODC encerrou o suporte a código customizado em .NET 8 em **10/11/2026**: depois dessa data não é possível enviar, atualizar nem instalar bibliotecas em .NET 8 ([Upgrading custom code libraries](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=02427545-b80a-4624-8de6-68e6e38efa6b)). O Forge também exige uma versão suportada ([Submit assets to Forge](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=c611c0a7-9a50-4c1d-9e8c-d51b7a237c3e)).

```bash
./build.sh            # testa, publica para linux-x64 e gera dist/SignDocsBrasilExternal-0.1.0.zip
./build.sh --skip-tests
```

O projeto escolhe o framework sozinho: `net10.0` com o SDK do .NET 10 (MSBuild 18+), `net8.0` com SDKs mais antigos. Com o .NET 8 o script ainda roda os testes e gera `dist/SignDocsBrasilExternal-0.1.0-net8.0-NOT-FOR-UPLOAD.zip`, que **não** deve ser enviado ao ODC. Para forçar: `-p:SignDocsTargetFramework=net10.0`.

O ZIP segue o README do SDK: o **conteúdo** de `bin/Release/<tfm>/linux-x64/publish/` vai na **raiz** do ZIP ([External libraries SDK README](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=955feaca-cda0-492f-9b84-d5c89281692e)).

### Testes

```bash
dotnet test                                    # 48 testes offline
set -a; . ~/.config/signdocs/n8n-hml-credential.env; set +a
SIGNDOCS_LIVE=1 dotnet test --filter Category=live   # opcional: token, criar sessão SEM owner, status, cancelar em HML
```

O teste ao vivo cria a sessão **sem `owner`**, então nenhum e-mail é enviado, e cancela a sessão no fim. Ele não imprime credenciais nem o `clientSecret` do signatário.

## Como enviar a biblioteca externa no ODC Portal

Segundo [Extend your apps with custom code](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=656e14cb-27b2-433f-835b-2535636e053b) (é preciso ter permissão para criar e alterar bibliotecas):

1. Gere o ZIP com `./build.sh` (SDK do .NET 10).
2. No **ODC Portal**, abra **Integrate › External Logic**.
3. Clique em **Create library**.
4. Envie `dist/SignDocsBrasilExternal-0.1.0.zip` e clique em **Continue**. Se houver erros, use **View errors**, corrija o código e clique em **Upload other file**.
5. Clique em **Review file contents** e confira se aparecem as 12 ações e as estruturas (`Outcome`, `SigningSession`, `Signer`...).
6. Clique em **Publish library** e aguarde o status **Finished successfully**.
7. Em **Version history**, use **Try library in an app** para testar antes de liberar.
8. Libere (*release*) a primeira versão. Depois disso a biblioteca pode ser consumida por apps e bibliotecas da organização.

Em seguida, siga o [ODC-STUDIO-GUIDE.md](ODC-STUDIO-GUIDE.md) para criar a biblioteca "SignDocs Brasil" e o app de demonstração.

## Limitações conhecidas (v0.1.0)

- Documentos de até ~5 MB por causa do limite de 5,5 MB do ODC (a API aceitaria 10 MB). O tipo **File** do ODC (`IOSFile`, SDK ≥ 1.7.0) evitaria esse limite ([Working with file values](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=b2fb0646-b8e6-4098-b262-65d03ab3cf99)) e está previsto para uma próxima versão.
- Sem ações para registrar webhooks, etapas de transação, biometria/enrollment, aparência (*appearance*), `signerConfidentiality`, `referenceImage`, mTLS ou `private_key_jwt`.
- O cache de token é *best-effort*: cada contêiner frio do ODC pede um token novo.
- Testado apenas offline e contra HML; a validação de upload do ODC só acontece no Portal (não temos como rodá-la aqui).

## Licença

MIT. Veja [LICENSE](LICENSE). Ao submeter ao Forge, os Termos do Repositório da OutSystems aplicam BSD-3-Clause por padrão, a menos que outra licença seja indicada na submissão (veja o guia).
