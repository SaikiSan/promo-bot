# Bot de Promoções

Coleta preços no Mercado Livre, detecta promoções reais a partir do histórico de preço e publica as melhores num grupo de WhatsApp. Nicho inicial: beleza e maquiagem. As categorias são só configuração.

```
[Coletor ML] ──> RabbitMQ: PromotionFound ──> [Publicador WhatsApp] ──> Evolution API ──> Grupo
   (schema ml)                                   (schema publisher)
```

- **Coletor** (`collector-ml`, porta 5101): a cada 2 h busca os termos de cada categoria, grava o histórico de preço (só quando muda), detecta a oferta, calcula o score e monta a mensagem. A promoção nasce como `awaiting_link`. Quando você informa o link de afiliado, ela é publicada no RabbitMQ.
- **Publicador** (`publisher-whatsapp`, porta 5102): guarda as ofertas recebidas e, a cada 20 min, envia a de maior score ao grupo, respeitando o horário de silêncio, o teto diário e o intervalo de 24 h por produto.

Arquitetura, padrões e decisões: [`docs/ARQUITETURA_REFERENCIA.md`](docs/ARQUITETURA_REFERENCIA.md).

---

## Requisitos

- Docker com Docker Compose.
- Para compilar e testar fora do Docker: .NET SDK 9 (`global.json`). Os testes de integração usam Testcontainers, então precisam do Docker rodando.

## Rodar localmente

```bash
cp .env.example .env        # preencha as senhas e a EVOLUTION_API_KEY (só letras e números)
docker compose up -d --build
```

| Serviço | Endereço |
|---|---|
| Coletor ML (API + docs Scalar) | http://localhost:5101 |
| Publicador WhatsApp (API + docs Scalar) | http://localhost:5102 |
| RabbitMQ (painel) | http://localhost:15672 (usuário/senha do `.env`) |
| Evolution API | http://localhost:8080 (header `apikey`) |
| PostgreSQL | localhost:5432, banco `promo` (schemas `ml` e `publisher`) |

Com `ASPNETCORE_ENVIRONMENT=Development` (padrão do `.env.example`), cada serviço aplica as próprias migrations ao subir. Em outro ambiente, aplique antes:

```bash
dotnet tool restore
dotnet ef database update -p src/Promo.Collector.MercadoLivre.Infrastructure -s src/Promo.Collector.MercadoLivre.Infrastructure
dotnet ef database update -p src/Promo.Publisher.WhatsApp.Infrastructure -s src/Promo.Publisher.WhatsApp.Infrastructure
```

A string de conexão vem de `ConnectionStrings__PromoDb`.

Na primeira vez, suba o publicador antes de liberar ofertas. A fila `promotion-found` só passa a existir quando ele inicia; eventos publicados antes disso se perdem.

## Conectar o WhatsApp

Use um número secundário: a Evolution API é uma integração não oficial (Baileys), e o WhatsApp pode bloquear números que enviam mensagens automáticas.

1. Abra **http://localhost:5102/whatsapp/qrcode** no navegador. Isso cria a instância (`EVOLUTION_INSTANCE`) e mostra o QR code.
2. No celular: WhatsApp → **Aparelhos conectados** → **Conectar um aparelho** → leia o QR. Ele expira em poucos segundos; se expirar, recarregue a página.
3. Confira: `GET http://localhost:5102/whatsapp/status` deve mostrar `"state": "open"`. `GET /health/whatsapp` responde 200 quando conectado e 503 enquanto não.
4. Descubra o grupo: `GET http://localhost:5102/whatsapp/groups` lista os grupos do número, com o JID (ex.: `120363000000000000@g.us`).
5. Coloque o JID em `WHATSAPP_GROUP_JID` no `.env` e rode `docker compose up -d publisher-whatsapp`.

A sessão fica salva no volume `evolution_instances`, então não é preciso ler o QR de novo a cada reinício.

## Autorizar o Mercado Livre

A API do Mercado Livre exige token OAuth em todos os endpoints.

1. Crie um app em https://developers.mercadolivre.com.br → **Minhas aplicações**.
2. Cadastre a redirect URI. O portal exige `https`, então o repositório traz uma página de callback em `docs/callback.html`, publicada pelo GitHub Pages (Settings → Pages → branch `main`, pasta `/docs`): `https://lucas-frizzi.github.io/promo-bot/callback`. A página recebe o `code` e o envia sozinha para `POST http://localhost:5101/auth/mercadolivre/code`. A API libera CORS só para a origem da redirect URI configurada. Se o navegador bloquear a chamada ao localhost, a página mostra um `curl` pronto para colar no terminal.
   - Se o portal aceitar `http`, dá para usar direto `http://localhost:5101/auth/mercadolivre/callback`, que troca o código sem passar por página externa.
3. Preencha `ML_CLIENT_ID`, `ML_CLIENT_SECRET` e `ML_REDIRECT_URI` no `.env` e rode `docker compose up -d collector-ml`.
4. Abra **http://localhost:5101/auth/mercadolivre/login** e autorize.
5. Confira em `GET /auth/mercadolivre/status`.

Os tokens ficam em `ml.oauth_tokens` e são renovados sozinhos.

> **Validação pendente:** o cliente usa a busca de catálogo (`/products/search` → `/products/{id}`), mas ainda não foi testado com credenciais reais. Rode `POST http://localhost:5101/collections/bases/run`; se vier erro ou produto sem preço, verifique o log com `docker logs promo_collector_ml`.

## Fluxo do dia a dia

1. O coletor roda sozinho a cada 2 h. Para rodar uma categoria agora: `POST http://localhost:5101/collections/{categoria}/run`.
2. Veja as ofertas que aguardam link: `GET http://localhost:5101/promotions?status=awaiting_link`. Cada item traz `productUrl` e `message`.
3. Gere o link de afiliado no portal de afiliados do Mercado Livre e informe:
   ```bash
   curl -X PATCH http://localhost:5101/promotions/{id}/affiliate-link \
        -H 'content-type: application/json' -d '{"affiliateLink":"https://mercadolivre.com/sec/..."}'
   ```
   A mensagem é regerada com o link e a oferta vai para o publicador. Ofertas expiradas (mais de 2 h) não aceitam mais link: a próxima coleta cria uma nova se o preço continuar bom.
4. O publicador envia sozinho. Para acompanhar: `GET http://localhost:5102/candidates?pendingOnly=true` e `GET http://localhost:5102/deliveries`. Para enviar agora, ignorando silêncio e teto: `POST http://localhost:5102/publishing/send-next?ignoreSchedule=true`.

## Configuração

As configurações ficam no `appsettings.json` de cada API. Como os arquivos vão dentro da imagem, depois de editar rode `docker compose up -d --build <serviço>`. Qualquer chave também pode ser sobrescrita por variável de ambiente no `docker-compose.yml`, com `__` como separador (ex.: `Publisher__Schedule__DailyLimit: "30"`).

### Categorias (`src/Promo.Collector.MercadoLivre.Api/appsettings.json` → `Collection`)

```jsonc
"Collection": {
  "Enabled": true,                 // liga/desliga a coleta periódica
  "IntervalMinutes": 120,          // intervalo padrão; também define a validade da promoção
  "DefaultEmoji": "💄",
  "Filters": { "MinPrice": 10, "BlockedWords": ["kit", "refil", "amostra", "usado", "miniatura"] },
  "Categories": [
    { "Name": "bases",   "SearchTerms": ["base liquida", "base matte"] },
    { "Name": "batons",  "SearchTerms": ["batom matte", "batom liquido"], "Emoji": "💋" },
    { "Name": "perfumes", "SearchTerms": ["perfume feminino"], "Emoji": "🌸",
      "IntervalMinutes": 240, "MinPrice": 50, "BlockedWords": ["decant"], "Enabled": true }
  ]
}
```

- Para adicionar uma categoria, basta um novo item em `Categories`. `IntervalMinutes`, `Emoji` e `MinPrice` sobrescrevem os padrões. As `BlockedWords` da categoria **somam** às globais; a comparação é por palavra inteira e ignora acentos e maiúsculas.
- `Detection` controla quando é oferta. Os valores padrão:
  - 15% abaixo da mediana de 30 dias;
  - ou menor preço em 90 dias, com pelo menos 5% abaixo da mediana;
  - ou, com menos de 7 dias de histórico, 30% de desconto sobre o "de" da loja (nesse caso a confiança é baixa e o score é reduzido);
  - dedup: uma promoção por produto a cada 24 h, salvo se o preço cair mais 5%.
- `Score` traz os pesos da fórmula do score.

### Publicador (`src/Promo.Publisher.WhatsApp.Api/appsettings.json` → `Publisher`)

| Chave | Padrão | O que faz |
|---|---|---|
| `IntervalMinutes` | 20 | Intervalo entre envios |
| `RandomDelaySeconds` | 45 | Espera aleatória extra em cada intervalo |
| `Schedule.QuietStartHour` / `QuietEndHour` | 23 / 7 | Horário de silêncio (iguais = desligado) |
| `Schedule.DailyLimit` | 20 | Envios com sucesso por dia (0 = sem limite) |
| `ProductCooldownHours` | 24 | Não repete o mesmo produto nesse intervalo |
| `MaxAttemptsPerCandidate` | 3 | Falhas antes de desistir de uma oferta |
| `TimeZone` | America/Sao_Paulo | Fuso do silêncio e do teto diário |

## Testes

```bash
dotnet test Promo.sln
```

- `Promo.Collectors.Core.Tests`: detecção, score, dedup, filtros e formatador da mensagem (unitários).
- `Promo.Collector.MercadoLivre.Tests` e `Promo.Publisher.WhatsApp.Tests`: fluxo completo com Postgres em container (Testcontainers), loja e WhatsApp falsos.

Se a máquina só tiver o runtime do .NET 10, rode com `DOTNET_ROLL_FORWARD=Major dotnet test Promo.sln`.

## Estrutura

```
src/
  Promo.Contracts/                         evento PromotionFound (RabbitMQ)
  Promo.Collectors.Core/                   domínio e casos de uso comuns aos coletores
  Promo.Collector.MercadoLivre.Api/        endpoints, Program
  Promo.Collector.MercadoLivre.Infrastructure/  EF/Dapper (schema ml), cliente e OAuth do ML, job
  Promo.Publisher.WhatsApp.{Domain,Application,Infrastructure,Api}/
tests/
docker/postgres/init-databases.sh          cria o banco da Evolution API
```

Um novo coletor (Amazon, Shopee) segue o molde do Mercado Livre: um projeto `Api` e um `Infrastructure` com seu schema, implementando `IStoreClient` e os repositórios. O fluxo de coleta, a detecção, a mensagem e o evento vêm do `Promo.Collectors.Core`.
