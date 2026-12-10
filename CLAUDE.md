# Bot de Promoções — Instruções para o Claude Code

Sistema que coleta preços em lojas online (Mercado Livre, Amazon e Shopee), detecta promoções reais a partir do histórico de preço e publica as melhores num grupo de WhatsApp. Nicho inicial: **beleza e maquiagem**, mas as categorias precisam ser modulares (adicionar categoria = configuração, não código).

**Escopo deste primeiro ciclo:** só o coletor do **Mercado Livre** e o **publicador de WhatsApp**. Amazon e Shopee entram depois, seguindo o mesmo molde.

---

## ⚠️ PASSO 0 — Ler o projeto de referência ANTES de escrever qualquer código

Existe um projeto chamado **`viblue_new`** em `<CAMINHO_DO_VIBLUE_NEW>` (pergunte ao usuário se o caminho não estiver preenchido). **Toda a arquitetura deste projeto deve seguir o mesmo padrão do `viblue_new`.**

### O que fazer

1. Leia o `viblue_new` inteiro com foco em estrutura e padrões, não em regra de negócio.
2. Gere o arquivo `docs/ARQUITETURA_REFERENCIA.md` neste repositório, documentando o que encontrou:
   - **Estrutura da solution:** projetos, camadas, dependências entre eles, nomes de pastas.
   - **Domain:** como são as entidades (classe base? Id tipado? construtores privados + factory?), value objects, enums, eventos de domínio, regras de validação dentro da entidade.
   - **CQRS:** como são escritos Commands, Queries e Handlers (MediatR ou implementação própria? interfaces base? onde ficam os arquivos? um arquivo por command ou agrupados?).
   - **Validação:** FluentValidation? pipeline behavior? onde é registrada?
   - **Retorno de resultados:** Result pattern, exceptions, Notification pattern? Como erros chegam à API?
   - **Persistência:** EF Core? Dapper? Repository + Unit of Work? Configuração de entidades (Fluent API, `IEntityTypeConfiguration`), migrations, convenção de nomes no banco.
   - **API:** Controllers ou Minimal API? Versionamento, Swagger, padrão de rotas, DTOs de request/response.
   - **Mensageria:** como o RabbitMQ é usado (MassTransit? cliente puro?), se houver.
   - **Injeção de dependência:** extension methods por camada (`AddApplication()`, `AddInfrastructure()`…)?
   - **Configuração:** `appsettings`, Options pattern, secrets.
   - **Logging e observabilidade:** Serilog? sinks?
   - **Testes:** frameworks (xUnit/NUnit), bibliotecas (FluentAssertions, NSubstitute/Moq, Bogus, Testcontainers), organização.
   - **Docker:** Dockerfile e docker-compose, se houver.
   - **Versões:** .NET, pacotes NuGet principais com versão.
   - **Convenções de código:** idioma dos nomes (português/inglês), `.editorconfig`, nullable, file-scoped namespaces, records vs classes.
3. **Pare e mostre ao usuário um resumo do `ARQUITETURA_REFERENCIA.md`**, perguntando se está correto e se algo deve ser diferente aqui. Só comece a implementação depois da confirmação.

### Regras sobre o `viblue_new`

- **Copie padrões, não código de negócio.** Não traga entidades, regras, nomes de clientes ou integrações do `viblue_new`.
- **Nunca copie** connection strings, chaves, tokens, URLs internas ou qualquer segredo.
- **Em caso de conflito:** padrões técnicos e tecnologias seguem o `viblue_new`; regras de negócio e modelo de dados seguem este documento.
- Se o `viblue_new` não cobrir algo que este projeto precisa (ex.: RabbitMQ, Worker Services), siga o estilo mais próximo dele e registre a decisão em `docs/ARQUITETURA_REFERENCIA.md`, numa seção "Decisões novas".

---

## Arquitetura do sistema

```
[Coletor ML] ──┐                                     ┌─> [Publicador WhatsApp] ─> Grupo
[Coletor AMZ] ─┼─> RabbitMQ: OfertaEncontrada ───────┤     (escolhe a melhor e envia)
[Coletor SHP] ─┘   (mensagem pronta + score)         └─> (futuro: site, Telegram)

Cada coletor: busca preço → grava histórico → detecta oferta → monta a mensagem → publica o evento
```

### Princípios

- **Cada serviço é dono dos próprios dados.** Um único Postgres, com **um schema por serviço** (`ml`, `amazon`, `shopee`, `publicador`). Nenhum serviço lê o schema de outro.
- **Comunicação entre serviços só pelo RabbitMQ.**
- **Os coletores gerenciam o próprio histórico de preço** e decidem o que é oferta.
- **A mensagem do WhatsApp é escrita pelo coletor.** O publicador só escolhe qual enviar e envia.
- **O código compartilhado entre serviços** fica restrito a:
  - `Promo.Contracts` — contratos das mensagens do RabbitMQ.
  - `Promo.Coletores.Core` — domínio comum dos coletores (entidades, enum, regra de detecção, cálculo de score, formatador de mensagem). Cada coletor implementa apenas o acesso à sua loja.
- **Clean Architecture** em todos os serviços, no padrão do `viblue_new`.

### Estrutura sugerida (ajustar aos nomes/camadas do `viblue_new`)

```
src/
  Promo.Contracts/
  Promo.Coletores.Core/                 → Domain + Application comuns aos coletores
  Promo.Coletor.MercadoLivre/           → Api/Worker + Infrastructure (cliente ML, schema ml)
  Promo.Publicador.WhatsApp/            → Domain / Application / Infrastructure / Api
tests/
  Promo.Coletores.Core.Tests/
  Promo.Coletor.MercadoLivre.Tests/
  Promo.Publicador.WhatsApp.Tests/
docker-compose.yml
docs/
  ARQUITETURA_REFERENCIA.md
```

### Tecnologias (todas open source)

- .NET (mesma versão do `viblue_new`)
- PostgreSQL
- RabbitMQ (MassTransit, a menos que o `viblue_new` use outra coisa)
- Evolution API (Docker) para o WhatsApp — API não oficial, baseada em Baileys
- Docker Compose para subir tudo localmente

---

## Modelo de dados

### Enum de tipos de desconto

Uma promoção pode combinar vários tipos (PIX + cupom + 11.11), por isso a coluna é um **array do enum**. Mapear com `NpgsqlDataSourceBuilder.MapEnum<TipoDesconto>()` / `HasPostgresEnum`.

```sql
CREATE TYPE tipo_desconto AS ENUM (
    'preco_reduzido',        -- queda de preço comum
    'cupom',
    'pix',
    'a_vista',               -- boleto / débito
    'oferta_relampago',
    'oferta_do_dia',
    'evento_sazonal',        -- 11.11, Black Friday, Dia das Mães...
    'leve_mais_pague_menos',
    'cashback',
    'primeira_compra'
);
```

```csharp
public enum TipoDesconto
{
    PrecoReduzido, Cupom, Pix, AVista, OfertaRelampago,
    OfertaDoDia, EventoSazonal, LeveMaisPagueMenos, Cashback, PrimeiraCompra
}
```

### Schema de cada coletor (exemplo: `ml`; Amazon e Shopee repetem a estrutura)

```sql
CREATE SCHEMA ml;

CREATE TABLE ml.produtos (
    id            BIGSERIAL PRIMARY KEY,
    id_externo    VARCHAR(50)  NOT NULL UNIQUE,      -- ex.: MLB123456789
    nome          VARCHAR(300) NOT NULL,
    url           TEXT         NOT NULL,
    imagem_url    TEXT,
    categoria     VARCHAR(100),
    criado_em     TIMESTAMPTZ  NOT NULL DEFAULT now()
);

CREATE TABLE ml.historico_precos (
    produto_id      BIGINT REFERENCES ml.produtos(id),
    preco           NUMERIC(10,2) NOT NULL,          -- preço no cartão
    preco_pix       NUMERIC(10,2),                   -- à vista / PIX, se diferente
    preco_original  NUMERIC(10,2),                   -- o "de" exibido pela loja
    coletado_em     TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (produto_id, coletado_em)
);

CREATE TABLE ml.promocoes (
    id                  BIGSERIAL PRIMARY KEY,
    produto_id          BIGINT REFERENCES ml.produtos(id),
    valor_original      NUMERIC(10,2) NOT NULL,     -- referência: mediana 30d (ou "de" da loja sem histórico)
    valor_final         NUMERIC(10,2) NOT NULL,     -- menor preço efetivo
    valor_pix           NUMERIC(10,2),
    desconto_pct        NUMERIC(5,2) GENERATED ALWAYS AS
                        (ROUND(100 * (1 - valor_final / valor_original), 2)) STORED,
    tipos_desconto      tipo_desconto[] NOT NULL,
    cupom_codigo        VARCHAR(50),
    evento              VARCHAR(50),                -- nome do evento quando 'evento_sazonal'
    parcelas_sem_juros  SMALLINT,                   -- NULL = sem parcelamento sem juros
    link_afiliado       TEXT,                       -- NULL enquanto o link não foi gerado
    mensagem            TEXT NOT NULL,              -- gerada pelo coletor
    score               NUMERIC(6,2) NOT NULL,
    status              VARCHAR(20) NOT NULL DEFAULT 'aguardando_link', -- aguardando_link | enviada | expirada
    criada_em           TIMESTAMPTZ NOT NULL DEFAULT now(),
    expira_em           TIMESTAMPTZ NOT NULL
);
```

- Gravar um registro em `historico_precos` **só quando o preço mudar** em relação ao último snapshot do produto.
- Índice em `historico_precos (produto_id, coletado_em DESC)`.

### Schema do publicador

```sql
CREATE SCHEMA publicador;

CREATE TABLE publicador.candidatas (
    id              BIGSERIAL PRIMARY KEY,
    loja            VARCHAR(20)  NOT NULL,
    oferta_id       BIGINT       NOT NULL,          -- id da promoção no schema do coletor
    score           NUMERIC(6,2) NOT NULL,
    mensagem        TEXT         NOT NULL,
    imagem_url      TEXT,
    link_afiliado   TEXT         NOT NULL,
    expira_em       TIMESTAMPTZ  NOT NULL,
    recebida_em     TIMESTAMPTZ  NOT NULL DEFAULT now(),
    UNIQUE (loja, oferta_id)
);

CREATE TABLE publicador.envios (
    id              BIGSERIAL PRIMARY KEY,
    candidata_id    BIGINT REFERENCES publicador.candidatas(id),
    canal           VARCHAR(20) NOT NULL DEFAULT 'whatsapp',
    enviada_em      TIMESTAMPTZ NOT NULL DEFAULT now(),
    mensagem_id     VARCHAR(100),
    erro            TEXT
);
```

---

## Contrato do evento (`Promo.Contracts`)

```csharp
public record OfertaEncontrada(
    string Loja,
    long OfertaId,
    decimal Score,
    string Mensagem,
    string? ImagemUrl,
    string LinkAfiliado,
    DateTimeOffset ExpiraEm);
```

O coletor só publica `OfertaEncontrada` quando a promoção **já tem link de afiliado**.

---

## Regras de negócio dos coletores (`Promo.Coletores.Core`)

### Ciclo de coleta

- Executa a cada **2 horas** (configurável via `appsettings`, por categoria).
- As categorias e os termos de busca vêm de configuração. Começar com maquiagem (bases, batons, máscaras de cílios, paletas, corretivos, pós).

### Detecção de oferta

Preço efetivo = o menor entre `preco` e `preco_pix`, descontado o cupom quando houver.

É oferta se **qualquer** condição for verdadeira:

1. Preço efetivo **≥ 15% abaixo da mediana dos últimos 30 dias** do próprio produto.
2. Preço efetivo é o **menor dos últimos 90 dias**.
3. **Sem histórico suficiente** (menos de 7 dias de dados): o desconto informado pela loja (`preco_original`) é **≥ 30%**. Nesse caso, marcar como baixa confiança, com score reduzido.

Todos os limites (15%, 30%, 7, 30 e 90 dias) vêm de configuração.

**Dedup:** não criar nova promoção para o mesmo produto em menos de 24 h, a não ser que o preço efetivo caia mais 5% em relação à última promoção.

**Filtros:** preço mínimo e lista de palavras bloqueadas (ex.: "kit", "refil", "amostra", "usado"), configuráveis.

### Score (inicial, ajustável)

```
score = desconto_real_pct × 0.6
      + min(economia_em_reais, 200) / 2 × 0.3
      + (é_menor_preço_90d ? 10 : 0)
      − (baixa_confiança ? 15 : 0)
```

### Expiração

`expira_em = criada_em + intervalo de coleta` (2 h). O publicador descarta candidatas expiradas. Se o preço continuar bom, a próxima coleta gera uma promoção nova, com a mensagem atualizada.

### Mensagem (formatação do WhatsApp)

Gerada pelo coletor no momento da criação da promoção. Linhas opcionais só aparecem quando o dado existe.

```
💄 {nome do produto, máx. ~80 caracteres}

~{valor_original}~ ➜ *{valor_final}* (-{desconto_pct}%)
💸 *{valor_pix} no PIX*                          ← se tipos_desconto contém pix/a_vista
💳 ou {n}x de {valor_parcela} sem juros         ← se parcelas_sem_juros
🎟️ Cupom: {cupom_codigo}                         ← se tipos_desconto contém cupom
🔥 {evento}                                      ← se evento_sazonal
📉 Menor preço dos últimos 90 dias               ← se aplicável

🛒 {link_afiliado}
```

Valores no formato `R$ 1.234,56` (cultura pt-BR). O formatador precisa de testes unitários para cada combinação de linhas opcionais.

---

## Coletor do Mercado Livre — particularidades

- Dados de produto e preço: API pública de desenvolvedores do Mercado Livre. **Verifique na documentação atual quais endpoints exigem token OAuth** e implemente a autenticação se necessário (credenciais em configuração, nunca no código).
- **Link de afiliado:** o Mercado Livre não tem API pública para gerar links de afiliado. Fluxo do MVP:
  1. A promoção é criada com `status = 'aguardando_link'` e `link_afiliado = NULL`.
  2. Endpoint `GET /promocoes?status=aguardando_link` lista as pendentes.
  3. Endpoint `PATCH /promocoes/{id}/link-afiliado` recebe o link (gerado manualmente pelo usuário no portal de afiliados), regera a mensagem com o link, muda o status para `enviada` e publica `OfertaEncontrada`.
- Respeitar rate limit, com retry/backoff (Polly ou o equivalente usado no `viblue_new`).
- `HttpClient` tipado via `IHttpClientFactory`.

---

## Publicador de WhatsApp — regras

- Consome `OfertaEncontrada` e grava em `publicador.candidatas` (idempotente por `loja + oferta_id`).
- A cada **N minutos** (configurável, ex.: 20 min) escolhe a candidata **de maior score**, que **não expirou** e cujo produto **não foi enviado nas últimas 24 h**, e envia.
- **Horário de silêncio** configurável (ex.: 23h–7h, sem envios).
- **Teto diário** de envios configurável.
- Envia imagem + legenda (a `mensagem`) via **Evolution API** (`sendMedia`) para o JID do grupo configurado.
- Registra cada envio (ou erro) em `publicador.envios`.
- Variação aleatória de alguns segundos entre envios.
- Endpoint de health que indica se a sessão da Evolution API está conectada.

---

## docker-compose.yml

Subir:

- `postgres` (com volume)
- `rabbitmq` (imagem com management UI)
- `evolution-api` (com volume para a sessão)
- Os serviços .NET, cada um com seu Dockerfile

Variáveis sensíveis via `.env` (com um `.env.example` no repositório e `.env` no `.gitignore`).

---

## Ordem de implementação

Faça em etapas e **pare ao fim de cada uma** para o usuário revisar:

1. **Passo 0:** ler o `viblue_new` e gerar `docs/ARQUITETURA_REFERENCIA.md`. Aguardar aprovação.
2. **Esqueleto:** solution, projetos, referências, DI, `docker-compose.yml`, `.env.example`. Tudo compila e `docker compose up` sobe a infraestrutura.
3. **Banco:** entidades, configurações e migrations dos schemas `ml` e `publicador`, com o enum `tipo_desconto`.
4. **Coletores.Core:** regra de detecção, dedup, score e formatador de mensagem, com testes unitários (séries de preço fictícias: queda real, "de/por" inflado, oscilação normal, sem histórico).
5. **Coletor ML:** cliente HTTP, job agendado, gravação de histórico, criação de promoções, endpoints de link de afiliado e publicação do evento.
6. **Publicador WhatsApp:** consumer, seleção por score, regras de envio e integração com a Evolution API.
7. **README** com como rodar localmente, conectar o WhatsApp (QR Code) e configurar categorias.

---

## Fora do escopo agora

- Coletores da Amazon (Creators API) e da Shopee (Affiliate Open API GraphQL). A estrutura deve deixar fácil adicioná-los depois.
- Site e Telegram.
- Painel admin com interface (por enquanto, só os endpoints).
