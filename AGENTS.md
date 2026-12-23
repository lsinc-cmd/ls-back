# AGENTS.md

## Contexto do projeto

Este projeto terá um aplicativo mobile para iOS e Android, construído com React Native, e um backend em C# com PostgreSQL. O trabalho inicial está concentrado no backend.

O backend deve ser um **monólito modular**: uma única aplicação implantável, organizada em módulos e camadas com responsabilidades claras. Não introduza microsserviços ou comunicação de rede entre módulos internos sem uma decisão explícita do projeto.

## Princípios de arquitetura

- Siga Clean Architecture e mantenha as regras de negócio no núcleo da aplicação.
- Mantenha baixo acoplamento e alta coesão. Cada componente deve ter uma responsabilidade clara.
- As dependências apontam para dentro: infraestrutura e apresentação podem depender da Application e do Domain; Domain não depende das outras camadas.
- Domain e Application não devem depender de bibliotecas, detalhes de banco de dados, HTTP ou frameworks de infraestrutura.
- Prefira interfaces e contratos explícitos nos limites entre camadas. Evite dependências ocultas, estado global e acesso direto a implementações concretas.
- Não duplique regras de negócio em controllers, repositórios ou integrações externas.
- Não adicione abstrações, camadas, pacotes ou padrões sem uma necessidade concreta.

## Camadas e responsabilidades

### Domain

Contém o modelo e as regras centrais do negócio:

- Entidades com identidade e comportamento de negócio.
- Objetos de valor imutáveis, validados e comparados pelo seu valor.
- Regras e invariantes que não dependem de banco, HTTP ou framework.

Não coloque DTOs de API, modelos de persistência ou lógica de integração nesta camada.

### Application

Coordena os casos de uso e define os contratos necessários ao núcleo:

- **Usecases**: implementam fluxos da aplicação, validam pré-condições e coordenam operações de negócio.
- **Services**: lógica de aplicação compartilhada entre casos de uso, quando não pertence ao Domain.
- **Shared**: tipos e recursos realmente compartilhados pela Application, como resultados, erros e abstrações comuns. Evite transformá-lo em uma pasta genérica sem limites.
- Contratos (ports/interfaces) para repositórios, serviços externos e outros recursos dos quais os casos de uso precisam.

A Application não conhece as implementações concretas desses contratos.

### Infrastructure.Client

Implementa integrações com APIs e serviços externos:

- Clientes HTTP e configuração de comunicação com serviços externos.
- Conversão entre contratos externos e modelos internos.
- Tratamento de erros, timeout e resiliência no limite da integração.
- Implementações dos contratos definidos pela Application, quando aplicável.

Não deixe modelos ou exceções específicos de terceiros vazarem para Domain ou para os casos de uso.

### Infrastructure.Postgres

Implementa o acesso a dados usando PostgreSQL:

- Repositórios concretos e consultas de persistência.
- Configuração de conexão, mapeamento e migrações do banco.
- Conversão entre o modelo de persistência e os tipos usados pela Application/Domain.

As decisões de negócio pertencem ao Domain ou à Application, não às consultas ou aos repositórios. Não exponha detalhes do PostgreSQL para os controllers.

### WebAPI

Expõe os casos de uso por HTTP:

- Controllers para receber requisições, chamar os casos de uso e devolver respostas HTTP.
- Conversão entre contratos HTTP e entradas/saídas da Application.
- Configuração do pipeline HTTP, autenticação e composição das dependências.

Controllers devem permanecer finos: não implementam regras de negócio, não acessam PostgreSQL diretamente e não chamam APIs externas por conta própria.

### Testes

Mantenha uma camada de testes separada do código de produção, organizada de forma coerente com as camadas e módulos do backend. Ela deve contemplar, conforme aplicável:

- **Testes unitários**: verificam regras de negócio e casos de uso de forma isolada, sem depender de banco de dados, rede ou serviços externos.
- **Testes de integração**: verificam a colaboração entre componentes e a integração com recursos reais ou controlados, como PostgreSQL e APIs externas.
- **Testes de contrato**: verificam que os contratos entre a WebAPI, clientes externos e outros sistemas são respeitados por quem os fornece e por quem os consome.
- **Testes funcionais**: verificam fluxos completos do ponto de vista da aplicação, exercitando endpoints e resultados observáveis.

Ao criar uma funcionalidade ou alterar comportamento existente, avalie quais desses tipos de teste podem cobrir a mudança e implemente os testes adequados. Escolha os testes pelo comportamento e pelos limites afetados; não é necessário aplicar todos os tipos a toda mudança. Mudanças sem teste devem ter uma justificativa clara, como ausência de comportamento verificável ou infraestrutura de teste ainda indisponível.

- Ao concluir e implementar uma funcionalidade, crie um commit que registre as mudanças relacionadas. Use uma mensagem clara e objetiva, mantenha o commit focado e não inclua alterações alheias à funcionalidade.

## Direção das dependências

```text
WebAPI ────────────────> Application ─────────────> Domain
  ├──> Infrastructure.Client ──────────────────> Application
  └──> Infrastructure.Postgres ────────────────> Application
```

As setas indicam dependência de código. A composição das implementações concretas acontece na borda da aplicação, normalmente na configuração da WebAPI. Domain não referencia nenhuma outra camada.

## Regras para mudanças

- Antes de adicionar ou alterar código, identifique a camada responsável e preserve os limites descritos aqui.
- Para um novo fluxo, comece pelo caso de uso e pelos contratos necessários na Application; implemente persistência e integrações nas respectivas camadas de infraestrutura; exponha-o pela WebAPI.
- Reutilize componentes existentes antes de criar novos. Se uma mudança exigir atravessar camadas, faça isso por contratos explícitos.
- Mantenha nomes e convenções consistentes com o código já existente. Não escolha frameworks, bibliotecas ou padrões de projeto sem necessidade e sem compatibilidade com as decisões do repositório.
- Se uma alteração parecer exigir dependência apontando para fora do núcleo, ou colocar lógica de negócio na infraestrutura ou na API, reveja o desenho antes de implementá-la.

## Qualidade do código

- Siga os princípios SOLID de forma pragmática, aplicando-os para manter responsabilidades claras, acoplamento baixo e código fácil de estender e testar. Evite abstrações desnecessárias.
- Escreva código que seja claro por si só. Evite comentários; use-os apenas quando forem necessários para explicar uma decisão ou comportamento que não seja evidente pelo código.
- Deixe linhas em branco entre métodos e blocos de código com responsabilidades distintas para facilitar a leitura. Evite blocos extensos e densos.

## Commits

- Ao concluir e implementar uma funcionalidade, crie um commit que registre as mudanças relacionadas.
- Use uma mensagem clara e objetiva que descreva o propósito do commit.
- Mantenha cada commit focado na funcionalidade concluída; não inclua alterações alheias a ela.

## Qualidade do código

- Siga SOLID de forma pragmática: mantenha responsabilidades claras, dependa de abstrações nos limites necessários e prefira mudanças pequenas e coesas. Não crie abstrações sem uma necessidade concreta.
- Escreva código claro por si só. Evite comentários que apenas repitam o que o código faz; use comentários somente para registrar contexto, restrições ou decisões que não possam ser expressas claramente no código.
- Separe métodos e blocos de código com linhas em branco quando isso ajudar a distinguir responsabilidades e facilitar a leitura. Evite blocos extensos e densos.

### Object Calisthenics

Use as regras abaixo como exercícios e heurísticas para melhorar encapsulamento, coesão e legibilidade. Aplique-as com bom senso em C#: não sacrifique clareza, convenções do .NET ou requisitos de serialização e persistência para obedecer a uma regra literalmente.

1. **Um nível de indentação por método**: reduza aninhamentos com cláusulas de guarda e extração de métodos quando isso deixar o fluxo mais claro; evite dividir código em métodos minúsculos sem propósito.
2. **Evite `else`**: prefira retornos antecipados ou outras estruturas que deixem os caminhos explícitos. Use `else` quando a alternativa for mais clara e simples.
3. **Dê significado aos primitivos e às strings**: crie objetos de valor para conceitos de domínio com validação, identidade semântica ou comportamento próprio. Não envolva todo tipo primitivo sem necessidade.
4. **Use coleções de primeira classe quando houver comportamento**: encapsule coleções que tenham regras, invariantes ou operações próprias. Para listas simples, não crie um tipo wrapper sem benefício claro.
5. **Evite encadeamentos longos de chamadas**: prefira delegar comportamento ao objeto responsável e reduza o conhecimento de detalhes internos de outros objetos. Use LINQ e APIs fluentes quando tornarem o código mais legível.
6. **Não abrevie nomes**: escolha nomes claros e completos, mantendo abreviações técnicas ou de domínio amplamente estabelecidas quando forem mais naturais e inequívocas.
7. **Mantenha entidades e classes focadas**: reduza tipos que acumulam responsabilidades e extraia conceitos coesos. Não imponha um limite arbitrário de linhas.
8. **Questione classes com muitos campos de instância**: vários campos podem indicar responsabilidades misturadas, mas estruturas coesas, DTOs e modelos de configuração podem precisar de mais de dois. Avalie o desenho em vez de aplicar um limite fixo.
9. **Encapsule estado e comportamento**: prefira operações de domínio a expor estado mutável e permitir alterações sem validação. Em C#, propriedades são apropriadas para DTOs, contratos de serialização, configuração e persistência; não evite propriedades automaticamente quando forem a forma idiomática e necessária.
