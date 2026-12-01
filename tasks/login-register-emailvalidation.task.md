# Histórias de usuário: cadastro, verificação de e-mail e login

## Objetivo

Permitir que uma pessoa crie uma conta com nome, e-mail e senha, confirme que controla o endereço de e-mail e, depois, entre no app mobile. O backend emite um JWT de acesso e um refresh token após autenticação bem-sucedida.

## Decisões de fluxo

- O cadastro cria a conta inicialmente com e-mail **pendente de verificação**.
- A confirmação do e-mail é um use case separado do cadastro.
- Uma conta só pode fazer login depois de confirmar o e-mail.
- Após a confirmação, o backend retorna um resultado de negócio, como `EMAIL_VERIFIED`. O app interpreta esse resultado e navega para a tela de login.
- O backend emite e valida tokens. O app mobile armazena os tokens em armazenamento seguro do sistema: Keychain no iOS ou Keystore no Android.
- O JWT de acesso tem vida curta. O refresh token é usado para obter novos tokens e deve ser rotacionado quando utilizado.

## Fluxo principal

1. A pessoa envia nome, e-mail e senha para `registerUseCase`.
2. O backend valida os dados, cria uma conta pendente e envia um código de verificação ao e-mail.
3. A pessoa informa o código em `emailValidationUseCase`.
4. O backend confirma o e-mail e retorna `EMAIL_VERIFIED`.
5. O app navega para a tela de login.
6. A pessoa envia e-mail e senha para `loginUseCase`.
7. Se as credenciais forem válidas e o e-mail estiver confirmado, o backend retorna JWT de acesso e refresh token.
8. O app guarda os tokens no armazenamento seguro e envia o JWT de acesso nas chamadas protegidas.

---

## Use case: `registerUseCase`

### História

**Como** visitante, **quero** criar uma conta informando meu nome, e-mail e senha e receber um código por e-mail, **para** confirmar meu endereço e começar a usar o app.

### Entradas

| Campo      | Obrigatório | Regras iniciais                                                                                     |
| ---------- | ----------: | --------------------------------------------------------------------------------------------------- |
| `name`     |         Sim | Não pode estar vazio após remover espaços no início e no fim.                                       |
| `email`    |         Sim | Deve ter formato válido; normalizar espaços e maiúsculas/minúsculas antes de verificar duplicidade. |
| `password` |         Sim | Deve atender à política de senha definida pelo produto.                                             |

### Critérios de aceite

1. Dado que nome, e-mail e senha são válidos e o e-mail ainda não está cadastrado, quando o cadastro for solicitado, então a conta é criada como pendente de verificação.
2. A senha é armazenada usando hash apropriado para senhas; nunca é persistida ou registrada em texto puro.
3. Um código aleatório de verificação é gerado e enviado ao e-mail informado.
4. A resposta indica que a confirmação do e-mail é necessária, por exemplo `EMAIL_VERIFICATION_REQUIRED`.
5. Se faltar um campo obrigatório ou o e-mail tiver formato inválido, a conta não é criada e a função retorna um erro de validação.
6. Se o e-mail já estiver cadastrado, a função não cria uma segunda conta e retorna o erro previsto pelo contrato da API.
7. A conta ainda não pode autenticar-se enquanto o e-mail estiver pendente de confirmação.

### Resposta de sucesso sugerida

```json
{
  "status": "EMAIL_VERIFICATION_REQUIRED"
}
```

### Falhas esperadas

- Campos obrigatórios ausentes ou inválidos.
- E-mail já cadastrado.
- Falha ao persistir a conta ou enviar o e-mail.

---

## Use case: `emailValidationUseCase`

### História

**Como** pessoa que acabou de se cadastrar, **quero** informar o código recebido por e-mail, **para** confirmar que controlo esse endereço e liberar minha conta.

### Entradas

| Campo   | Obrigatório | Descrição                     |
| ------- | ----------: | ----------------------------- |
| `email` |         Sim | E-mail usado no cadastro.     |
| `code`  |         Sim | Código recebido nesse e-mail. |

### Critérios de aceite

1. Dado que existe uma conta pendente e o código corresponde, não expirou e ainda não foi usado, quando a validação for solicitada, então o e-mail é marcado como confirmado.
2. Após uma validação bem-sucedida, o código não pode ser reutilizado.
3. A função retorna um resultado de negócio, por exemplo `EMAIL_VERIFIED`; não retorna o nome de uma rota ou tela específica do app.
4. O app interpreta `EMAIL_VERIFIED` e navega para a tela de login.
5. Se o código estiver incorreto, expirado ou já tiver sido usado, a conta continua pendente e a função retorna um erro de validação.
6. As tentativas de validação devem ser limitadas para reduzir tentativas automatizadas de adivinhação do código.
7. A função não emite tokens de acesso ou refresh durante a confirmação; a pessoa entra pelo fluxo de login.

### Resposta de sucesso sugerida

```json
{
  "status": "EMAIL_VERIFIED"
}
```

O app pode mapear esse resultado para sua navegação interna, por exemplo `appnavigation:loginpage`, sem fazer o backend depender da estrutura de telas.

### Falhas esperadas

- Conta ou solicitação de verificação não encontrada.
- Código inválido, expirado ou já utilizado.
- Limite de tentativas excedido.

---

## Use case: `loginUseCase`

### História

**Como** pessoa com conta e e-mail confirmado, **quero** entrar usando meu e-mail e senha, **para** acessar minha conta no app.

### Entradas

| Campo      | Obrigatório | Descrição                 |
| ---------- | ----------: | ------------------------- |
| `email`    |         Sim | E-mail associado à conta. |
| `password` |         Sim | Senha da conta.           |

### Critérios de aceite

1. Dado que o e-mail existe, a senha está correta e o e-mail foi confirmado, quando o login for solicitado, então a função retorna um JWT de acesso e um refresh token.
2. Se a conta ainda não confirmou o e-mail, o login não emite tokens e retorna um resultado que informa que a confirmação é necessária.
3. Se o e-mail ou a senha estiverem incorretos, o login falha sem indicar qual dos dados estava errado.
4. O backend não retorna nem registra a senha em texto puro.
5. O refresh token é rotacionado ao ser usado para renovar a autenticação; o token anterior deixa de ser válido.
6. O app armazena os tokens no armazenamento seguro da plataforma e envia o JWT de acesso nas chamadas autenticadas, via `Authorization: Bearer <token>`.
7. Cada função protegida do backend valida a assinatura e os campos relevantes do JWT, incluindo emissor, destinatário e expiração. Apenas decodificar o JWT não é validação suficiente.

### Resposta de sucesso sugerida

```json
{
  "accessToken": "<jwt>",
  "refreshToken": "<refresh-token>",
  "tokenType": "Bearer",
  "expiresIn": 900
}
```

`expiresIn` é ilustrativo; a duração do token deve ser definida na configuração de autenticação.

### Falhas esperadas

- Campos obrigatórios ausentes.
- Credenciais inválidas.
- E-mail ainda não confirmado.
- Conta bloqueada ou desativada, caso esse estado seja suportado pelo produto.

---

## Pontos a definir na implementação

- Política de senha e mensagens de validação.
- Duração e algoritmo/configuração do JWT de acesso.
- Duração, persistência, rotação e revogação do refresh token.
- Duração do código de verificação e política de reenvio.
- Comportamento público quando o e-mail já existe, considerando privacidade e prevenção de enumeração de contas.
- Provedor de envio de e-mail e formato da mensagem.
- Se haverá logout e revogação explícita de refresh token nesta primeira entrega.
