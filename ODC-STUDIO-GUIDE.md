# Guia ODC Studio: biblioteca "SignDocs Brasil", webhook, app de demonstração e Forge

*English: exact steps to build, in ODC Studio, the "SignDocs Brasil" library that wraps the SignDocsBrasilExternal external library, a webhook receiver app with a demo, and to submit everything to Forge.*

Este guia parte do ponto em que a biblioteca externa **SignDocsBrasilExternal** já foi enviada, publicada e liberada no ODC Portal (veja o [README](README.md#como-enviar-a-biblioteca-externa-no-odc-portal)).

Referências oficiais usadas (documentação OutSystems, versão Markdown):

| Regra | Fonte |
|---|---|
| Upload, publicação, release e compartilhamento de lógica externa | [Extend your apps with custom code](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=656e14cb-27b2-433f-835b-2535636e053b) |
| Atributos e tipos do SDK | [SDK README](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=955feaca-cda0-492f-9b84-d5c89281692e), [SDK Reference](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=d0d3ddbd-f243-4273-a2a6-78df0e3ae5ab) |
| Sem estado, latência por chamada, limite de 5,5 MB, ILogger | [Best practices for using external libraries](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=b80a6b0e-69be-435d-85bc-29c194c28126) |
| 95 s por execução, 5,5 MB de payload, REST exposto com timeout de 60 s, eventos de até 2 min | [OutSystems system requirements for ODC](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=D940C32D-0409-4D49-B6FE-BB831E5EF12C) |
| .NET 8 encerrado em 10/11/2026; usar .NET 10 | [Upgrading custom code libraries](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=02427545-b80a-4624-8de6-68e6e38efa6b) |
| Settings, **Is secret**, settings herdados de bibliotecas | [Configure app settings](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=0624bc73-64c2-45bb-a740-c4cef83989fc) |
| Eventos (criados em apps; parâmetros básicos, Text ≤ 2000, payload ≤ 10 KB) | [Implement events in ODC](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=8517ea53-04e1-4f9d-b707-524259744ff9) |
| Submissão ao Forge | [Submit assets to Forge](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=c611c0a7-9a50-4c1d-9e8c-d51b7a237c3e), [Document your Forge asset](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=C5331351-418A-4B72-AB9E-0CBE317A97D9), [Forge](https://extranetprdintegrations.outsystems.net/Documentation_API/rest/getContentMarkdown/doc?Guid=8a1edbeb-2a5c-48f6-a5c2-8b2b15a538bf) |
| Licença padrão BSD-3 no Forge | [Repository Terms of Use, §3.5](https://www.outsystems.com/legal/repository-terms-of-use) |

Os nomes de menus abaixo seguem a documentação. Onde a documentação não descreve o clique exato, o passo está marcado com **(verificar no Studio)**.

---

## Visão geral

```
SignDocsBrasilExternal   (biblioteca externa C#; credenciais em cada chamada)
        ▲
SignDocs Brasil          (biblioteca ODC; lê Settings; é o asset principal do Forge)
        ▲
SignDocs Brasil Demo     (app ODC; telas de demonstração + endpoint REST do webhook + evento)
```

Por que o webhook fica num **app** e não na biblioteca: no ODC, APIs REST expostas e eventos pertencem a apps. A documentação de eventos diz que eventos são criados "in an app", e o guia de migração O11 → ODC trata "[Library exposing a REST API](https://success.outsystems.com/documentation/11/outsystems_11_to_odc_migration/o11_to_odc_migration_code_patterns/library_exposing_a_rest_api/)" como padrão que precisa ser refatorado. Por isso a biblioteca expõe só `VerifyWebhookSignature`, e o app de demonstração mostra o endpoint que você copia para o seu próprio app.

Pré-requisitos:

- Uma organização ODC (a **ODC Personal Edition** gratuita serve para montar e testar; confirme no seu tenant se ela permite criar bibliotecas externas e submeter ao Forge).
- Permissão para criar e alterar bibliotecas no ODC Portal.
- Credenciais da API SignDocs Brasil (HML para testar). Elas são criadas pelo assistente de planos em <https://app.signdocs.com.br> (conta PJ). O `clientSecret` aparece **uma única vez**.

---

## Parte 1: biblioteca "SignDocs Brasil"

### 1.1 Criar a biblioteca

1. Abra o **ODC Studio** e entre na sua organização.
2. Clique em **Create** › **Library** **(verificar no Studio)**.
3. Nome: `SignDocs Brasil`. Descrição curta: *Assinatura eletrônica SignDocs Brasil: sessões de assinatura, envelopes com vários signatários, download do documento assinado e verificação de webhooks.*
4. Ícone: em **Edit properties** da biblioteca, troque o ícone pelo arquivo `src/SignDocsBrasilExternal/resources/signdocs.png` deste repositório. O Forge exige descrição curta e ícone editáveis no asset original (Submit assets to Forge › Prerequisites).

### 1.2 Adicionar a dependência da biblioteca externa

1. Abra **Manage dependencies** (ícone de tomada, ou Ctrl+Q).
2. Procure `SignDocsBrasilExternal`.
3. Marque **todas** as ações e **todas** as estruturas (`Outcome`, `Signer`, `MetadataEntry`, `SigningSessionRequest`, `EnvelopeRequest`, `EnvelopeSignerRequest`, `AccessTokenInfo`, `SigningSession`, `SigningSessionStatus`, `CancelledSigningSession`, `ResentInvite`, `Envelope`, `EnvelopeSession`, `EnvelopeSessionSummary`, `EnvelopeDetails`, `CancelledEnvelope`, `DocumentFile`).
4. Clique em **Save**.

As ações e estruturas de bibliotecas externas são somente leitura no ODC Studio (Extend your apps with custom code).

### 1.3 Criar os Settings

Em **Data** › **Settings**, clique com o botão direito na pasta e escolha **Add Setting**. Crie uma pasta `SignDocsBrasil` (**Add folder**) e, dentro dela:

| Nome | Tipo | Is secret | Valor padrão | Descrição |
|---|---|---|---|---|
| `SignDocsClientId` | Text | No | (vazio) | Client ID da API SignDocs Brasil. |
| `SignDocsClientSecret` | Text | **Yes** | (não tem: settings secretos não têm valor padrão) | Client secret da API. |
| `SignDocsEnvironment` | Text | No | `hml` | `hml` (homologação) ou `prod`. |
| `SignDocsWebhookSecret` | Text | **Yes** | (não tem) | Segredo devolvido no registro do webhook. |

Publique a biblioteca depois de criar os Settings. Os valores são preenchidos **por app consumidor e por estágio** no ODC Portal: app › **Configuration** › **Settings**. A documentação diz que essa tela "also lists settings inherited from libraries".

> Nunca devolva settings secretos para lógica de cliente (Configure app settings › *Don't return secret settings to the client*).

### 1.4 Ações de servidor públicas (wrappers)

Para cada ação da biblioteca externa (exceto `VerifyWebhookSignature`, ver 1.5), crie uma **Server Action** com o mesmo nome, **Public = Yes**, que repassa os Settings. Exemplo completo para `CreateSigningSession`:

1. Em **Logic**, clique com o botão direito em **Server Actions** › **Add server action**. Nome: `CreateSigningSession`. **Public**: Yes. **Description**: copie a descrição da ação externa.
2. Parâmetros de entrada:
   - `Request` (tipo `SigningSessionRequest`, Is Mandatory = Yes)
   - `IdempotencyKey` (Text, Is Mandatory = No)
3. Parâmetros de saída:
   - `Outcome` (tipo `Outcome`)
   - `Session` (tipo `SigningSession`)
4. Arraste a ação `CreateSigningSession` de **SignDocsBrasilExternal** para o fluxo e preencha:
   - `ClientId` = `Settings.SignDocsClientId`
   - `ClientSecret` = `Settings.SignDocsClientSecret`
   - `Environment` = `Settings.SignDocsEnvironment`
   - `Request` = `Request`
   - `IdempotencyKey` = `IdempotencyKey`
5. Adicione um **Assign**: `Outcome` = `CreateSigningSession.Outcome`; `Session` = `CreateSigningSession.Session`.
6. Ligue ao **End**.

Repita o padrão (Settings nas três primeiras entradas, demais entradas repassadas, saídas atribuídas) para:

| Ação pública | Entradas (além dos Settings) | Saídas |
|---|---|---|
| `GetAccessToken` | (nenhuma) | `Outcome`, `TokenInfo` |
| `CreateSigningSession` | `Request`, `IdempotencyKey` | `Outcome`, `Session` |
| `GetSigningSessionStatus` | `SessionId` | `Outcome`, `Status` |
| `CancelSigningSession` | `SessionId` | `Outcome`, `Result` |
| `ResendSigningInvite` | `SessionId`, `DeliverVia` (Text List), `IdempotencyKey` | `Outcome`, `Result` |
| `CreateEnvelope` | `Request`, `IdempotencyKey` | `Outcome`, `Envelope` |
| `AddEnvelopeSigner` | `EnvelopeId`, `Request`, `IdempotencyKey` | `Outcome`, `Session` |
| `GetEnvelope` | `EnvelopeId` | `Outcome`, `Envelope` |
| `CancelEnvelope` | `EnvelopeId` | `Outcome`, `Result` |
| `GetCombinedDocument` | `EnvelopeId` | `Outcome`, `Document` |
| `DownloadSignedDocument` | `TransactionId`, `PresignedUrl` | `Outcome`, `Document` |

Boas práticas para essas ações:

- **Não** lance exceção quando `Outcome.Success = False`. Devolva o `Outcome` e deixe o app decidir. Se preferir exceções, crie uma variante `...OrRaise` que lança uma User Exception com `Outcome.ErrorCode` + `Outcome.ErrorDetail`.
- **Não** grave em log `Session.ClientSecret`, `Session.SignerLink`, `Document.DownloadUrl` nem `Document.Content`.
- Cada ação externa custa uma chamada HTTPS a mais (Best practices › *Latency*). Evite chamá-las em loops de tela.

### 1.5 `VerifyWebhookSignature` (pública)

1. Server Action `VerifyWebhookSignature`, **Public** = Yes, **Function** = No.
2. Entradas: `SignatureHeader` (Text), `TimestampHeader` (Text), `RawBody` (Text).
3. Saída: `IsValid` (Boolean).
4. Chame `SignDocsBrasilExternal.VerifyWebhookSignature` com `WebhookSecret` = `Settings.SignDocsWebhookSecret`, os três textos e `ToleranceSeconds` = `300`.
5. `IsValid` = `VerifyWebhookSignature.IsValid`.

O algoritmo é o do SDK oficial: HMAC-SHA256 em hexadecimal minúsculo de `"{timestamp}.{corpo bruto}"`, comparação em tempo constante e timestamp com no máximo 300 s de diferença. Os cabeçalhos enviados pela SignDocs são `X-SignDocs-Signature`, `X-SignDocs-Timestamp` e `X-SignDocs-Webhook-Id`.

### 1.6 Ação de verificação de configuração

Crie `CheckConfiguration` (Public = Yes) que chama `GetAccessToken` e devolve `Outcome` e `TokenInfo`. Ela é útil para uma tela de diagnóstico no app consumidor.

### 1.7 Publicar e liberar

1. Clique em **1-Click Publish**.
2. No ODC Portal, libere a versão `0.1.0` da biblioteca (bibliotecas são versionadas por *release*; isso é pré-requisito do Forge).

---

## Parte 2: app "SignDocs Brasil Demo" (demonstração + webhook)

### 2.1 Criar o app

1. **Create** › **App** › **Reactive Web App** **(verificar no Studio)**. Nome: `SignDocs Brasil Demo`.
2. Em **Manage dependencies**, adicione **SignDocs Brasil** (todas as ações públicas). Se o Studio pedir as estruturas usadas nas assinaturas (`Outcome`, `SigningSessionRequest`, etc.), adicione-as também a partir de **SignDocsBrasilExternal**.
3. Publique uma vez e, no ODC Portal, abra o app › **Configuration** › **Settings** e preencha `SignDocsClientId`, `SignDocsClientSecret`, `SignDocsEnvironment` (`hml`) e, depois do passo 2.5, `SignDocsWebhookSecret`.

### 2.2 Entidade

Em **Data** › **Entities**, crie `SignatureRequest`:

| Atributo | Tipo |
|---|---|
| `Id` | Long Integer (identificador automático) |
| `DocumentName` | Text (250) |
| `SignerName` | Text (250) |
| `SignerEmail` | Email |
| `SessionId` | Text (100) |
| `TransactionId` | Text (100) |
| `Status` | Text (20) |
| `EvidenceId` | Text (100) |
| `CreatedOn` | Date Time |
| `CompletedOn` | Date Time |

Não crie atributo para `ClientSecret` ou `SignerLink`: eles são credenciais do signatário e não precisam ser guardados.

### 2.3 Tela "Nova solicitação" (enviar PDF para assinatura)

1. Crie a tela `NewRequest` com: widget **Upload** (variável local `FileContent` Binary Data, `FileName` Text), inputs `SignerName`, `SignerCpf`, `SignerEmail`, um **Dropdown** `PolicyProfile` com `CLICK_ONLY` e `CLICK_PLUS_OTP`, e um checkbox `SendInviteByEmail`.
2. Validação no cliente: arquivo obrigatório, tamanho até ~4 MB (o ODC limita entradas de código customizado a 5,5 MB **no total**, e o conteúdo vai em base64 dentro da requisição da API).
3. Botão **Enviar para assinatura** → Server Action `SendForSignature`:
   1. Monte `SigningSessionRequest`:
      - `PolicyProfile` = `PolicyProfile`
      - `Signer.Name` = `SignerName`; `Signer.UserExternalId` = um id seu (ex.: `"demo-" + GetUserId()`); `Signer.Cpf` = `SignerCpf`; `Signer.Email` = `SignerEmail`
      - `DocumentContent` = `FileContent`; `DocumentFilename` = `FileName`
      - Se `SendInviteByEmail`: `OwnerName` = nome do usuário logado; `OwnerEmail` = e-mail do usuário logado. **A SignDocs só envia o convite quando `OwnerEmail` está preenchido e é diferente do e-mail do signatário.**
      - `ExpiresInMinutes` = `1440`
   2. `IdempotencyKey` = `GenerateGuid()`. Guarde o mesmo valor se for repetir a chamada depois de uma falha.
   3. Chame `CreateSigningSession`.
   4. Se `Outcome.Success`: crie o registro `SignatureRequest` com `SessionId`, `TransactionId`, `Status` e `CreatedOn` = `CurrentDateTime()`.
   5. Senão: mostre `Outcome.ErrorCode` + `Outcome.ErrorDetail` num feedback para o **operador** (não para o signatário).
4. Assinatura pelo próprio usuário (opcional): se o signatário for o usuário logado, devolva `Session.SignerLink` **só para esse usuário** e use **Redirect to URL** (ou abra em nova aba). Nunca exiba o link para outra pessoa.

### 2.4 Tela "Solicitações" (lista de status)

1. Tela `Requests` com uma **Table** sobre `SignatureRequest` (ordenada por `CreatedOn` desc): DocumentName, SignerName, Status, CreatedOn, CompletedOn.
2. Botão **Atualizar** por linha → Server Action que chama `GetSigningSessionStatus(SessionId)` e atualiza `Status`, `CompletedOn` e `EvidenceId`. O webhook (2.5) atualiza sozinho, então isso é só reserva.
3. Botão **Cancelar** (visível se `Status = "ACTIVE"`) → `CancelSigningSession(SessionId)`.
4. Botão **Baixar assinado** (visível se `Status = "COMPLETED"`) → Server Action que chama `DownloadSignedDocument(TransactionId, "")` e devolve `Document.Content` e `Document.FileName`; no cliente use **Download** (`Document.Content`, `Document.FileName`). Se `Outcome.ErrorCode = "PAYLOAD_TOO_LARGE"`, faça **Redirect to URL** com `Document.DownloadUrl` (válida por ~1 h) para o navegador baixar direto.

### 2.5 Endpoint REST do webhook + evento

1. **Evento**: em **Events**, clique com o botão direito em **Events** › **Add Event**. Nome `OnSignDocsEvent`, **Public** = Yes (para outros apps tratarem). Parâmetros (só tipos básicos; Text ≤ 2000; payload ≤ 10 KB): `EventId` (Text), `EventType` (Text), `TransactionId` (Text), `SessionId` (Text), `EnvelopeId` (Text), `EvidenceId` (Text).
2. **Handler** (no mesmo app): Server Action `HandleSignDocsEvent` com os mesmos parâmetros. Ela atualiza `SignatureRequest` pelo `SessionId`: `SIGNING_SESSION.COMPLETED` → `Status = "COMPLETED"`, `CompletedOn` e `EvidenceId`; `SIGNING_SESSION.CANCELLED` → `CANCELLED`; `SIGNING_SESSION.EXPIRED` → `EXPIRED`. Torne-a idempotente: a mesma entrega pode chegar mais de uma vez (use `EventId`), e a ordem de chegada não é garantida. O handler precisa terminar em 2 minutos.
3. **Estrutura do payload**: crie a estrutura `SignDocsWebhookPayload` com `id`, `eventType`, `tenantId`, `transactionId`, `timestamp` (todos Text) e `data` (estrutura `SignDocsWebhookData` com `sessionId`, `envelopeId`, `evidenceId`, `status` e `completedAt`, Text). O corpo enviado pela SignDocs é `{"id","eventType","tenantId","transactionId","timestamp","data":{...}}`.
4. **API REST exposta**: em **Logic** › **Integrations** › **REST**, clique com o botão direito › **Expose REST API**. Nome `SignDocsWebhooks`. **Authentication**: None (a autenticação é a assinatura HMAC; documente isso porque o ODC sinaliza APIs expostas sem autenticação).
5. Adicione o método `Receive` com **HTTP Method** = POST e parâmetros de entrada:
   - `Signature` (Text), **Receive In** = Header, **Name in Request** = `X-SignDocs-Signature`
   - `Timestamp` (Text), **Receive In** = Header, **Name in Request** = `X-SignDocs-Timestamp`
   - `WebhookId` (Text, opcional), **Receive In** = Header, **Name in Request** = `X-SignDocs-Webhook-Id`
   - `Body` (**Text**), **Receive In** = Body

   O corpo precisa chegar **bruto**, byte a byte, porque a assinatura é calculada sobre ele. Com um parâmetro de corpo do tipo **Text**, a plataforma entrega o corpo sem desserializar. **(verificar no Studio: confirme com uma entrega de teste que `Body` chega idêntico ao enviado; se a plataforma reformatar o JSON, a verificação falha com `IsValid = False`.)**
6. Fluxo do método `Receive`:
   1. Chame `VerifyWebhookSignature(Signature, Timestamp, Body)` da biblioteca SignDocs Brasil.
   2. Se `IsValid = False`: use `SetStatusCode(401)` **(verificar no Studio o nome da ação de status HTTP disponível)** e termine. A SignDocs **não** repete entregas recusadas com 4xx.
   3. `JSONDeserialize` de `Body` para `SignDocsWebhookPayload`.
   4. **Trigger Event** `OnSignDocsEvent` com `EventId`, `EventType`, `TransactionId`, `data.sessionId`, `data.envelopeId`, `data.evidenceId`.
   5. Termine com 200. Responda rápido: APIs expostas têm timeout de 60 s, e a SignDocs repete entregas que recebem 5xx ou timeout.
7. Publique. A URL fica parecida com `https://<sua-org>.outsystems.app/SignDocsBrasilDemo/rest/SignDocsWebhooks/Receive` (confira o endpoint exato em **Expose REST API** › propriedades).
8. **Registrar o webhook na SignDocs** (fora do ODC; esta versão não tem ação para isso): chame `POST /v1/webhooks` com a URL acima e os eventos desejados (ex.: `SIGNING_SESSION.COMPLETED`, `SIGNING_SESSION.CANCELLED`, `SIGNING_SESSION.EXPIRED`, `ENVELOPE.ALL_SIGNED`), por exemplo com qualquer SDK oficial ou `curl`. Guarde o `secret` devolvido (ele só aparece nessa resposta) no Setting secreto `SignDocsWebhookSecret` do app (ODC Portal › app › Configuration › Settings). Use `POST /v1/webhooks/{webhookId}/test` para mandar uma entrega de teste.

### 2.6 Diagnóstico

Crie a tela `Settings` (só para administradores) com um botão que chama `CheckConfiguration` e mostra `Outcome.Success`, `TokenInfo.Scope` e `TokenInfo.ExpiresAt`. Nunca mostre os valores dos Settings.

---

## Parte 3: submissão ao Forge

Pré-requisitos (Submit assets to Forge):

- Nomes únicos no Forge.
- **Dependências primeiro**: a biblioteca "SignDocs Brasil" depende de **SignDocsBrasilExternal**, então a biblioteca externa tem de ser submetida antes. Ordem: (1) `SignDocsBrasilExternal`, (2) `SignDocs Brasil`, (3) opcionalmente `SignDocs Brasil Demo`.
- Descrição curta e ícone definidos no asset.
- Asset versionado: bibliotecas por *release*; apps por deploy para produção.
- Biblioteca externa com versão de .NET suportada (.NET 10; .NET 8 não é aceito desde 10/11/2026).
- Documentação de instalação e uso (Document your Forge asset).

Passos, para cada asset, na ordem acima:

1. Entre no **ODC Portal** e abra **Forge**.
2. Clique em **Submit to Forge**. Assets que não cumprem os pré-requisitos aparecem desabilitados; passe o mouse para ver o motivo.
3. Selecione o asset e a versão (`0.1.0`) e clique em **Continue**. O assistente roda **Analyze requirements & dependencies**.
4. Descrição detalhada: copie de [FORGE-LISTING.md](FORGE-LISTING.md).
5. Tipo de biblioteca: **Integrations and connectors** (para o demo: **Templates, demos and samples**).
6. Imagens: capturas da tela `NewRequest`, da lista `Requests`, da página de assinatura hospedada e do fluxo no Studio (a dependência e uma ação wrapper). Elas precisam ser feitas no seu tenant.
7. Limitações conhecidas: copie a seção de FORGE-LISTING.md.
8. Licença (opcional editar): pelos [Repository Terms of Use §3.5](https://www.outsystems.com/legal/repository-terms-of-use), o asset é licenciado como **BSD-3-Clause** por padrão, a menos que você indique outra licença na submissão. Este repositório é **MIT**: indique MIT nesse passo ou aceite conscientemente o BSD-3.
9. Contato da equipe: `suporte@signdocs.com.br`.
10. Documentação: cole a seção "Documentação" de FORGE-LISTING.md (instalação, configuração dos Settings, uso, webhook).
11. Revise a prévia e clique em **Submit**.

Depois da submissão:

- O time do Forge da OutSystems revisa cada asset novo. Até a aprovação, só a sua organização o vê. **Não há prazo publicado** para essa revisão.
- Para acompanhar: Forge › Filters › **My assets** › **Submitted to Forge**.
- Selo **Trusted**: é opcional e tem critérios próprios de qualidade, funcionalidade e segurança definidos pela OutSystems. Não é necessário para publicar.
- **Novas versões**: libere a nova versão no Portal e use **Submit to Forge** de novo com o mesmo nome; preencha as **release notes** a partir do [CHANGELOG](CHANGELOG.md).
