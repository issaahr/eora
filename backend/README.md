# Backend

API REST desenvolvida em ASP.NET Core 10 utilizando Entity Framework Core e PostgreSQL.

<p align="center">
  <img src="https://img.shields.io/badge/.NET%2010-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/Entity%20Framework%20Core-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white" />
  <img src="https://img.shields.io/badge/xUnit-5C2D91?logo=.net&logoColor=white" />
</p>

## Estrutura

```text
backend
├── src
│   ├── Controllers
│   ├── Data
│   ├── DTOs
│   ├── Entities
│   ├── Enums
│   ├── Exceptions
│   ├── Middlewares
│   ├── Migrations
│   ├── Rules
│   ├── Services
│   └── Validators
└── tests
```

## Organização

O projeto segue uma arquitetura em camadas.

- Controllers recebem as requisições HTTP.
- Services concentram as regras de negócio.
- Validators validam os DTOs de entrada.
- Data contém o contexto do Entity Framework e os mapeamentos.
- DTOs representam contratos de entrada e saída.
- Rules encapsulam regras reutilizáveis que não dependem de infraestrutura.
- Exceptions definem exceções específicas da aplicação.

## Executando sem Docker

### Configurar User Secrets

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=expense-manager;Username=expense-manager;Password=<senha>"
```

### Subir apenas o banco

```bash
docker compose up postgres -d
```

### Executar a API

```bash
dotnet run
```

## Migrations

Criar migration:

```bash
dotnet ef migrations add NomeDaMigration
```

Aplicar migrations:

```bash
dotnet ef database update
```

## Testes

```bash
dotnet test
```

## Documentação

Com a aplicação rodando, o Swagger fica disponível em `/swagger`.

### Conta manual e histórico mensal

Pelo Livro-caixa, crie uma conta manual, registre uma despesa com a data da movimentação e confira o mês. Para exercitar o mesmo fluxo pelo Swagger, use dados fictícios.

| Operação | Requisição | Resultado esperado |
| --- | --- | --- |
| Criar uma conta manual | `POST /api/Account` com `{"name":"Carteira de teste"}` | `201` com o ID da conta |
| Lançar uma despesa | `POST /api/Transaction/manual-expense` com `{"accountId":1,"description":"Mercado de teste","amount":89.50,"transactionDate":"2026-10-31"}`. Use o ID retornado no passo anterior. | `201` com a despesa criada |
| Conferir o mês | `GET /api/Transaction/history?month=2026-10-01` | `200` com a despesa de 31 de outubro |
| Conferir o mês seguinte | `GET /api/Transaction/history?month=2026-11-01` | `200` com lista vazia em um banco de teste sem outros lançamentos |

O filtro `month` exige o primeiro dia do mês. O histórico usa a data informada no lançamento e inclui transações vinculadas a contas.
