# Túnel de desenvolvimento — acesso à API pela internet

Guia operacional para publicar uma API (ou web) do Agilium em uma URL HTTPS temporária
acessível pela internet a partir de outras máquinas, sem abrir portas no roteador e sem
criar conta na Cloudflare.

> Levantamento e validação executados em 2026-12-31 na máquina `DESKTOP-9I03G60`.
> Nenhum fonte Delphi, banco ou configuração legada foi alterado.

## 1. Decisão e alternativas

| Opção | Situação | Observação |
|---|---|---|
| **Cloudflare Quick Tunnel (`cloudflared tunnel --url`)** | **ADOTADA** (DECISÃO) | Grátis, sem conta, HTTPS na borda, URL `https://<aleatorio>.trycloudflare.com`, encerra junto com o processo. |
| Cloudflare Named Tunnel + Access | Alternativa recomendada (PENDENTE) | Exige conta Cloudflare/domínio; permite exigir login (Zero Trust) antes de chegar à API. |
| ngrok | Não usada | Exige conta/token e tem limites no plano gratuito. |
| localtunnel (`npx localtunnel`) | Não usada | Menos estável e sem HTTPS confiável em alguns cenários. |
| Encaminhamento de portas no roteador | Não usada | Expõe a máquina inteira, exige IP público e configuração de firewall/roteador. |
| VS Code Port Forwarding | Complementar | Depende do IDE aberto e da sessão; não é scriptável como serviço. |

O túnel é **somente para desenvolvimento/homologação**. Não use com dados sensíveis de
produção nem o deixe aberto sem necessidade.

## 2. Pré-requisitos

- Serviço local em execução na porta publicada (ex.: Manager API `dotnet run --launch-profile lan` → `http://0.0.0.0:5179`).
- Saída de internet HTTPS/UDP (porta 7844 QUIC; se QUIC falhar o cloudflared cai para HTTP/2 sobre TCP 7844).
- `cloudflared.exe`: o script procura no `PATH`, depois em `%LOCALAPPDATA%\Agilium\tools\cloudflared.exe` e, se não existir, baixa o release oficial do GitHub (v2026.12.2 baixado em 2026-12-31).

## 3. Scripts entregues (`C:\Agilium.Backend\infrastructure\tunnel`)

| Arquivo | Finalidade |
|---|---|
| `iniciar-tunel.ps1` | Abre o quick tunnel do serviço escolhido, descubra a URL pública, grava o estado em `.runtime\tunnel-<servico>.json` e mantém o túnel em primeiro plano (Ctrl+C encerra). |
| `parar-tunel.ps1` | Encerra o `cloudflared` pelo PID do estado (todos os túneis ou `-Servico <nome>`). |
| `tunel-status.ps1` | Lista túneis ativos; com `-Testar` faz `GET` pela URL pública e mostra o HTTP. |
| `.gitignore` | Ignora `.runtime/` (estado e logs), portanto nada disso é versionado. |

Serviços e portas padrão:

| `-Servico` | Porta | Uso |
|---|---|---|
| `manager-api` | 5179 | Agilium Manager API (`/api/v1/info`) |
| `pdv-api` | 5154 | Agilium PDV API (`/api/v1/info`) |
| `manager-web` | 4200 | Angular dev server do Manager |
| `pdv-web` | 4201 | Angular dev server do PDV |
| `custom` | — | exige `-Porta <n>` |

Parâmetros extras: `-Porta` (sobrescreve a porta), `-Cloudflared` (caminho do exe),
`-NaoBaixar` (não baixa o binário), `-TimeoutSegundos` (espera da URL, padrão 40).

## 4. Como usar

```powershell
cd C:\Agilium.Backend\infrastructure\tunnel

# publica a Agilium Manager API (localhost:5179)
.\iniciar-tunel.ps1 -Servico manager-api

# em outra janela: status e teste pela URL publica
.\tunel-status.ps1 -Testar

# encerra o tunel
.\parar-tunel.ps1 -Servico manager-api
```

Ao iniciar, o script imprime a URL pública (ex.: `https://<aleatorio>.trycloudflare.com`).
O estado fica em `.runtime\tunnel-<servico>.json` e os logs em
`.runtime\cloudflared-<servico>*.log`.

Observação: se a máquina local já tiver consultado o DNS antes da propagação, o cache
negativo pode retornar "O nome não existe"; execute `ipconfig /flushdns` e repita.

## 5. Acesso pelas outras máquinas

Do lado de outra máquina (internet, 4G, outra rede):

```powershell
# teste de disponibilidade
curl.exe https://<aleatorio>.trycloudflare.com/api/v1/info

# autenticacao (JWT de 15 min emitido pela propria API)
curl.exe -X POST https://<aleatorio>.trycloudflare.com/api/v1/auth/login `
  -H "Content-Type: application/json" -d '{"login":"<usuario>","senha":"<senha>",...}'

# chamada autenticada
curl.exe -H "Authorization: Bearer <token>" https://<aleatorio>.trycloudflare.com/api/v1/users
```

- **App Mobile (MAUI)**: apontar a base URL para a URL do túnel; não há CORS para clientes nativos.
- **Frontend web em outra máquina**: o `proxy.conf.json` da outra máquina deve apontar para a
  URL do túnel; como o navegador chama uma origem diferente de `http://localhost:4200/4201`,
  o CORS bloqueia. Para evitar CORS, publique o próprio dev server com
  `.\iniciar-tunel.ps1 -Servico manager-web` (mesma origem, o proxy local resolve a API).
- **PDV API**: não estava em execução e ainda precisa de `ConnectionStrings:LegacyMySql` e
  `Jwt:SigningKey` no `appsettings.Development.json` (ver `REDE_LOCAL.md`); depois use
  `.\iniciar-tunel.ps1 -Servico pdv-api`.

## 6. Evidências da validação (2026-12-31)

| Verificação | Resultado |
|---|---|
| Túnel `manager-api` aberto (`cloudflared 2026.12.2`, PID 14120) | URL `https://exempt-captured-gravity-blanket.trycloudflare.com` (aleatória, válida só enquanto o processo estiver ativo) |
| `GET /api/v1/info` pela URL pública | `200` → `{"application":"Agilium.Manager.API","version":"0.1.0","framework":"net9.0","status":"operational"}` |
| `GET /api/v1/users` sem token pela URL pública | `401` (JWT continua obrigatório; a API não ficou aberta) |
| Preflight `OPTIONS` com `Origin` externo | `204` sem cabeçalhos `Access-Control-Allow-Origin` (CORS segue restrito a `http://localhost:4200`) |
| `tunel-status.ps1 -Testar` | túnel listado como ativo e URL respondendo |
| DNS | o host novo leva dezenas de segundos para resolver; cache negativo local exigiu `ipconfig /flushdns` |

## 7. Segurança e limites

- A URL do quick tunnel é pública: qualquer pessoa que a conheça alcança a API. A única
  barreira é o JWT da aplicação; o endpoint de login é público e fica exposto a tentativas
  de força bruta.
- Use senhas fortes e usuários de teste; **não** publique dados reais nem deixe o túnel
  aberto após a homologação. Encerre com `.\parar-tunel.ps1`.
- **Não túnule a porta 3306 (MySQL)** nem qualquer porta além das APIs/webs. Os scripts só
  publicam ports de serviço (ou `-Porta` escolhida); nunca use `-Porta 3306`.
- A URL muda a cada execução; não a registre em documentação como endereço fixo.
- O quick tunnel não tem autenticação na borda (sem Cloudflare Access, sem WAF). Para
  restringir por identidade, será necessário um túnel nomeado com Cloudflare Zero Trust
  (conta + domínio) — decisão pendente.
- O `cloudflared` mantém uma conexão de saída; não é necessário liberar porta de entrada
  no firewall do Windows nem no roteador.
- Token JWT expira em 15 minutos e não há refresh; a cada login um novo token é emitido.

## 8. Arquivos e referências

| Caminho | Conteúdo |
|---|---|
| `C:\Agilium.Backend\infrastructure\tunnel\*.ps1` | scripts de abertura, status e encerramento |
| `C:\Agilium.Backend\infrastructure\tunnel\.runtime\` | estado/logs da execução (ignorado pelo Git) |
| `C:\Agilium.Backend\docs\planejamento-nova-arquitetura\infrastructure\TUNEL_DEV.md` | cópia espelho deste documento |
| `infrastructure\REDE_LOCAL.md` | compartilhamento na rede local (LAN) |

## 9. Pendências

- Confirmar acesso a partir de uma máquina realmente externa (celular em 4G ou outra rede).
- Decidir se o PDV API também será publicado (depende da configuração local dele).
- Definir se haverá túnel nomeado com Cloudflare Access para ambientes de homologação compartilhados.
- Rotina para abrir o túnel junto com o perfil `lan` e encerrá-lo ao final da sessão.
