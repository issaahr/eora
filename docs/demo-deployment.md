# Publicação da demonstração do Eora

A demonstração é uma instalação separada, com banco e usuários fictícios. Use uma instância do PostgreSQL 16 separada de qualquer instalação privada.

## Preparar a publicação

1. Gere as imagens com `docker build -t eora-api ./backend` e `docker build --target production -t eora-web ./frontend`.
2. Configure a API com `ASPNETCORE_ENVIRONMENT=Production`, `Swagger__Enabled=true`, `AllowedHosts` com o domínio publicado e `Security__TrustedProxies__0` com o IP do proxy imediato. Use o gerenciador de segredos da plataforma para `ConnectionStrings__DefaultConnection`. Configure `Security__DataProtectionKeyPath` com um volume persistente acessível à API.
3. Aplique as migrations antes de liberar tráfego. No ambiente de release, forneça a conexão administrativa pelo gerenciador de segredos e execute `dotnet ef database update --project backend/src` com a mesma revisão da imagem. Provisione usuários fictícios usando o comando descrito no [README do backend](../backend/README.md#acesso-individual).
4. Configure HTTPS na borda. Encaminhe `/api`, `/swagger` e `/health`, incluindo seus subcaminhos, para a API na porta 8080. Encaminhe o restante para o frontend na porta 80. O proxy imediato deve fornecer `X-Forwarded-For` e `X-Forwarded-Proto`. Use essa mesma origem pública no navegador.
5. Confira `/health`, `/swagger/index.html`, uma gravação autenticada com dados fictícios e a rejeição de uma gravação sem CSRF. Acesse uma rota do frontend diretamente para verificar o fallback da navegação.

## Pluggy

Mantenha credenciais, itens e tráfego do Meu Pluggy pessoal fora da demonstração. Para homologar integrações com o provedor, crie uma aplicação Pluggy dedicada, use o conector sintético Pluggy Bank e injete os segredos só no ambiente de homologação. Registre o resultado quando a leitura e a entrega de eventos tiverem sido executadas. [Sandbox oficial](https://docs.pluggy.ai/en/docs/guides/sandbox)

A prova com uma instituição real segue o roteiro local da HEM-11, na branch `feature/hem-11-pluggy-feasibility`. Cabe ao titular autorizar as leituras. Registre na issue apenas as conclusões de cobertura e estabilidade, com os dois ciclos identificados como observados ou pendentes. [HEM-11](https://github.com/issaahr/eora/issues/11)
