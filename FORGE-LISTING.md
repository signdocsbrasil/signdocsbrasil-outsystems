# Rascunho do anúncio no Forge / Forge listing draft

Textos para colar no assistente **Submit to Forge** do ODC Portal. O Forge pede: descrição curta (vem do asset), descrição detalhada, tipo de biblioteca, imagens, limitações, licença, contato e documentação ([Submit assets to Forge](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=c611c0a7-9a50-4c1d-9e8c-d51b7a237c3e)).

| Campo | Valor |
|---|---|
| Nome do asset | `SignDocs Brasil` (e, antes dele, a dependência `SignDocsBrasilExternal`) |
| Tipo | Library › Integrations and connectors |
| Versão | 0.1.0 |
| Licença | MIT (indicar na submissão; sem indicação vale BSD-3-Clause pelos [Repository Terms §3.5](https://www.outsystems.com/legal/repository-terms-of-use)) |
| Contato | suporte@signdocs.com.br |
| Site / docs | https://signdocs.com.br · https://docs.signdocs.com.br |
| Código-fonte | https://github.com/signdocsbrasil/signdocsbrasil-outsystems |

---

## Português (pt-BR)

### Descrição curta

Assinatura eletrônica e digital (ICP-Brasil) com a API SignDocs Brasil: envie documentos para assinatura, acompanhe o status e baixe o PDF assinado.

### Descrição detalhada

**SignDocs Brasil** conecta seus apps ODC à API de assinatura eletrônica da SignDocs Brasil, plataforma brasileira de assinatura com trilha de evidências, OTP, biometria facial e certificado digital ICP-Brasil.

Com esta biblioteca você:

- **Envia um documento para assinatura** com uma única ação (`CreateSigningSession`): a SignDocs hospeda a página de assinatura, e você pode convidar o signatário por e-mail ou abrir a assinatura para o próprio usuário logado no seu app.
- **Coleta várias assinaturas no mesmo documento** com envelopes paralelos ou sequenciais (`CreateEnvelope` + `AddEnvelopeSigner`). No modo sequencial, a SignDocs convida cada signatário na vez dele.
- **Acompanha o andamento** por consulta (`GetSigningSessionStatus`, `GetEnvelope`) ou, melhor, por **webhooks** verificados com HMAC-SHA256 (`VerifyWebhookSignature`).
- **Baixa o documento assinado** como Binary Data (`DownloadSignedDocument`, `GetCombinedDocument`).
- **Cancela e reenvia convites** (`CancelSigningSession`, `CancelEnvelope`, `ResendSigningInvite`).

Feito para o ODC: credenciais em **Settings secretos**, resultado padronizado (`Outcome` com `Success`, `HttpStatus`, `ErrorCode`, `ErrorDetail`) em vez de exceções, retentativas automáticas em limites de taxa e indisponibilidades dentro do tempo máximo do ODC, e chave de idempotência em toda criação para nunca duplicar documentos.

Perfis de verificação disponíveis: clique (`CLICK_ONLY`), clique + OTP por e-mail/SMS/WhatsApp (`CLICK_PLUS_OTP`), certificado digital ICP-Brasil (`DIGITAL_CERTIFICATE`) e biometria facial (perfis `BIOMETRIC*`, contratados à parte). A escolha do perfil depende do nível de garantia que o seu caso exige.

Requer uma conta SignDocs Brasil com acesso à API (credenciais de homologação gratuitas pelo assistente de planos em app.signdocs.com.br).

### Limitações conhecidas

- O ODC limita entradas e saídas de código customizado a 5,5 MB no total. Use documentos de até ~4 MB. Documentos assinados maiores que 5,5 MB voltam com `PAYLOAD_TOO_LARGE` e uma URL temporária para o navegador baixar direto.
- O registro de webhooks é feito fora do ODC nesta versão (API `POST /v1/webhooks`).
- Não inclui etapas de transação avançadas, cadastro biométrico, personalização visual da página de assinatura, mTLS nem autenticação `private_key_jwt`.
- `ClientSecret` / `SignerLink` devolvidos na criação são a credencial do signatário: só podem ser mostrados a ele.
- Requer .NET 10 no ODC (a dependência `SignDocsBrasilExternal` é uma biblioteca externa em C#).

### Documentação

**Instalação**
1. No ODC Portal, abra **Forge**, procure **SignDocs Brasil** e clique em **Install**. A dependência `SignDocsBrasilExternal` é instalada junto.
2. No ODC Studio, abra seu app e, em **Manage dependencies**, adicione as ações de **SignDocs Brasil**.
3. Publique o app.

**Configuração**
1. No ODC Portal, abra seu app › **Configuration** › **Settings**.
2. Preencha `SignDocsClientId`, `SignDocsClientSecret` (secreto) e `SignDocsEnvironment` (`hml` para testes, `prod` para produção).
3. Se usar webhooks, preencha também `SignDocsWebhookSecret` (secreto).
4. Chame `CheckConfiguration` numa tela de administração para confirmar as credenciais.

**Uso básico**
1. Monte um `SigningSessionRequest` com `PolicyProfile`, `Signer` (Name, UserExternalId, Cpf ou Cnpj, Email) e `DocumentContent` (Binary Data do PDF).
2. Para a SignDocs enviar o convite por e-mail, preencha `OwnerName`/`OwnerEmail` (o e-mail precisa ser diferente do do signatário). Sem isso, você entrega o link.
3. Chame `CreateSigningSession` com uma `IdempotencyKey` (ex.: `GenerateGuid()` guardado no seu registro).
4. Se `Outcome.Success`, guarde `SessionId` e `TransactionId`. Se o signatário for o usuário logado, redirecione-o para `Session.SignerLink`.
5. Acompanhe por webhook ou `GetSigningSessionStatus`; quando `COMPLETED`, chame `DownloadSignedDocument(TransactionId)`.

**Webhooks**
Exponha um método REST POST no seu app que recebe os cabeçalhos `X-SignDocs-Signature` e `X-SignDocs-Timestamp` e o corpo bruto como Text, chama `VerifyWebhookSignature` e responde 401 se for inválido. O app de demonstração **SignDocs Brasil Demo** traz o exemplo completo.

---

## English

### Short description

Electronic and ICP-Brasil digital signatures with the SignDocs Brasil API: send documents for signature, track status and download the signed PDF.

### Detailed description

**SignDocs Brasil** connects your ODC apps to the SignDocs Brasil e-signature API, a Brazilian signing platform with an evidence trail, OTP, facial biometrics and ICP-Brasil digital certificates.

With this library you can:

- **Send a document for signature** with a single action (`CreateSigningSession`): SignDocs hosts the signing page, and you either invite the signer by e-mail or open the signing flow for your own logged-in end user.
- **Collect several signatures on one document** with parallel or sequential envelopes (`CreateEnvelope` + `AddEnvelopeSigner`). In sequential mode SignDocs invites each signer when their turn comes.
- **Track progress** by polling (`GetSigningSessionStatus`, `GetEnvelope`) or, better, with **webhooks** verified with HMAC-SHA256 (`VerifyWebhookSignature`).
- **Download the signed document** as Binary Data (`DownloadSignedDocument`, `GetCombinedDocument`).
- **Cancel and resend invites** (`CancelSigningSession`, `CancelEnvelope`, `ResendSigningInvite`).

Built for ODC: credentials in **secret Settings**, a standard result (`Outcome` with `Success`, `HttpStatus`, `ErrorCode`, `ErrorDetail`) instead of exceptions, automatic retries on rate limits and outages within ODC's execution limit, and an idempotency key on every create so documents are never duplicated.

Verification profiles: click (`CLICK_ONLY`), click + OTP by e-mail/SMS/WhatsApp (`CLICK_PLUS_OTP`), ICP-Brasil digital certificate (`DIGITAL_CERTIFICATE`) and facial biometrics (`BIOMETRIC*` profiles, contracted separately). Which profile to use depends on the level of assurance your use case requires.

Requires a SignDocs Brasil account with API access (free homologation credentials through the plan wizard at app.signdocs.com.br).

### Known limitations

- ODC limits custom code inputs and outputs to 5.5 MB in total. Keep documents under ~4 MB. Signed documents above 5.5 MB return `PAYLOAD_TOO_LARGE` plus a short-lived URL the browser can download directly.
- Webhook registration happens outside ODC in this version (`POST /v1/webhooks`).
- Advanced transaction steps, biometric enrollment, signing page branding, mTLS and `private_key_jwt` are not included.
- The `ClientSecret` / `SignerLink` returned on creation are the signer's credential: show them only to that signer.
- Requires .NET 10 in ODC (the `SignDocsBrasilExternal` dependency is a C# external library).

### Documentation

**Install**
1. In the ODC Portal, open **Forge**, search for **SignDocs Brasil** and click **Install**. The `SignDocsBrasilExternal` dependency is installed with it.
2. In ODC Studio, open your app and add the **SignDocs Brasil** actions in **Manage dependencies**.
3. Publish the app.

**Configure**
1. In the ODC Portal, open your app › **Configuration** › **Settings**.
2. Fill in `SignDocsClientId`, `SignDocsClientSecret` (secret) and `SignDocsEnvironment` (`hml` for testing, `prod` for production).
3. If you use webhooks, also fill in `SignDocsWebhookSecret` (secret).
4. Call `CheckConfiguration` from an admin screen to validate the credentials.

**Basic usage**
1. Build a `SigningSessionRequest` with `PolicyProfile`, `Signer` (Name, UserExternalId, Cpf or Cnpj, Email) and `DocumentContent` (the PDF's Binary Data).
2. To have SignDocs e-mail the invite, set `OwnerName`/`OwnerEmail` (it must differ from the signer's e-mail). Otherwise you deliver the link yourself.
3. Call `CreateSigningSession` with an `IdempotencyKey` (e.g. `GenerateGuid()` stored on your record).
4. If `Outcome.Success`, store `SessionId` and `TransactionId`. If the signer is the logged-in user, redirect them to `Session.SignerLink`.
5. Track it by webhook or `GetSigningSessionStatus`; when `COMPLETED`, call `DownloadSignedDocument(TransactionId)`.

**Webhooks**
Expose a REST POST method in your app that receives the `X-SignDocs-Signature` and `X-SignDocs-Timestamp` headers and the raw body as Text, calls `VerifyWebhookSignature`, and answers 401 when it is invalid. The **SignDocs Brasil Demo** app contains the full example.

---

## Release notes 0.1.0

pt-BR: Primeira versão. Sessões de assinatura, envelopes com vários signatários, download do documento assinado e verificação de webhooks, com credenciais em Settings secretos.

English: First release. Signing sessions, multi-signer envelopes, signed document download and webhook verification, with credentials in secret Settings.
