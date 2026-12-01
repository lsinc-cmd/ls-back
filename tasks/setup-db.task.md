# Task: configuração inicial do banco de dados PostgreSQL

## História

**Como** pessoa desenvolvedora do projeto, **quero** executar um PostgreSQL localmente com Docker e conectar o backend a ele, **para** desenvolver e persistir os dados da aplicação em um ambiente reproduzível.

## Objetivo

Preparar a configuração local do banco, a conexão por variáveis de ambiente e a primeira migration do schema, incluindo a tabela `users` necessária aos fluxos de cadastro, verificação de e-mail e login.

## Escopo

- Configurar um serviço PostgreSQL para desenvolvimento local usando Docker Compose.
- Fixar uma versão principal/estável do PostgreSQL na configuração, em vez de usar uma tag flutuante como `latest`.
- Configurar persistência local dos dados em volume nomeado do Docker.
- Configurar verificação de prontidão do banco (`healthcheck`).
- Documentar como iniciar, parar e reiniciar o banco local.
- Configurar a conexão do backend por variáveis de ambiente, sem credenciais embutidas no código.
- Adicionar um arquivo de exemplo de configuração, como `.env.example`, sem segredos reais.
- Configurar o mecanismo de migrations adotado pelo backend e criar a migration inicial da tabela `users`.

## Fora do escopo

- Configuração ou deploy de banco em produção.
- Backups, monitoramento e alta disponibilidade.
- Implementação dos use cases de cadastro, validação de e-mail ou login.
- Criação das tabelas de códigos de verificação e refresh tokens, a menos que sejam incluídas em uma task própria.
- Escolha definitiva de ORM ou biblioteca de acesso a dados sem antes confirmar a stack do backend.

## Requisitos da tabela `users`

| Campo               | Requisito                                                                              |
| ------------------- | -------------------------------------------------------------------------------------- |
| `id`                | Identificador primário único, preferencialmente UUID.                                  |
| `name`              | Nome da pessoa, obrigatório.                                                           |
| `email`             | E-mail obrigatório, normalizado pela aplicação e protegido por restrição de unicidade. |
| `password_hash`     | Hash da senha, obrigatório para contas com senha; nunca armazenar senha em texto puro. |
| `email_verified_at` | Timestamp anulável; nulo indica que o e-mail ainda não foi confirmado.                 |
| `created_at`        | Timestamp de criação do registro.                                                      |
| `updated_at`        | Timestamp da última atualização do registro.                                           |

O schema deve ser criado por migration versionada, para que outras pessoas desenvolvedoras possam recriar o banco de forma consistente. A estratégia de geração de UUID e os tipos/timestamps exatos devem seguir as convenções da stack escolhida.

## Critérios de aceite

1. Uma pessoa desenvolvedora consegue iniciar o banco local com o comando documentado de Docker Compose.
2. O serviço só é considerado pronto quando o healthcheck do PostgreSQL passar.
3. Os dados persistem ao parar e iniciar novamente os containers, usando o volume configurado.
4. As credenciais e a URL de conexão são fornecidas por variáveis de ambiente; nenhum segredo real é versionado.
5. O backend consegue abrir uma conexão usando a configuração local documentada.
6. A migration inicial cria a tabela `users` com os campos e restrições definidos nesta task.
7. A migration pode ser aplicada em um banco vazio usando o comando documentado.
8. Existe uma forma documentada de recriar o schema local a partir das migrations.
9. A documentação alerta que remover o volume do Docker apaga os dados locais persistidos.

## Subtasks sugeridas

- [ ] Confirmar stack do backend, versão do PostgreSQL e ferramenta de migrations compatível.
- [ ] Criar configuração Docker Compose para o serviço PostgreSQL, variáveis de ambiente, volume e healthcheck.
- [ ] Criar `.env.example` e garantir que o arquivo `.env` local não seja versionado.
- [ ] Configurar a conexão do backend a partir da URL/variáveis de ambiente.
- [ ] Criar a migration inicial da tabela `users` e sua restrição de unicidade para e-mail.
- [ ] Documentar comandos de inicialização, parada, aplicação de migrations e remoção intencional dos dados locais.
- [ ] Confirmar o fluxo completo: iniciar banco, aplicar migration e conectar o backend.

## Comandos locais esperados

Os comandos exatos dependem da estrutura final do repositório e da ferramenta escolhida. A documentação do projeto deve cobrir equivalentes a:

```text
iniciar o banco
verificar se está pronto
parar os containers sem remover os dados
aplicar migrations
recriar o banco local a partir das migrations
remover o volume somente quando se desejar apagar os dados locais
```

## Configuração de ambiente esperada

Usar variáveis de ambiente para, no mínimo, nome do banco, usuário, senha, host/porta e URL de conexão do backend. Os nomes exatos devem seguir as convenções da stack. O `.env.example` deve conter valores locais ilustrativos, nunca credenciais de produção.

## Decisões pendentes

- Qual é a linguagem/framework do backend?
- Qual ORM, query builder ou ferramenta de migrations será usado?
- Qual versão principal do PostgreSQL será fixada?
- O backend espera uma `DATABASE_URL` única ou variáveis separadas?
- A migration inicial criará somente `users`, ou as tabelas de verificação de e-mail e refresh tokens também entrarão no escopo inicial?
