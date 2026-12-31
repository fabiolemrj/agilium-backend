# Rede local — compartilhamento de recursos entre computadores

Guia operacional para colocar a máquina servidora do Agilium e as estações (PDV e
gestão) na mesma rede local, com os serviços acessíveis pelo IP do servidor.

> Levantamento feito em 2026-12-31 na máquina `DESKTOP-9I03G60` (WORKGROUP).
> Nenhuma configuração de firewall/rede foi alterada automaticamente: o ajuste exige
> PowerShell como Administrador e está nos scripts de `C:\Agilium.Backend\infrastructure\lan`.

## 1. Inventário descoberto na rede

Sub-rede ativa: `192.168.100.0/24` (interface Ethernet Realtek, 1 Gbps, perfil de rede
**Público**, gateway `192.168.100.1`). Descoberta feita com
`infrastructure\lan\descobrir-maquinas.ps1` (ping sweep + ARP + resolução de nome):

| IP | Nome | MAC | Resposta | Portas abertas |
|---|---|---|---|---|
| 192.168.100.1 | — | 64-13-ab-4d-10-dc | ping | 80 (roteador/painel) |
| 192.168.100.3 | — | 96-d0-84-71-7b-11 | ping | nenhuma das comuns |
| 192.168.100.6 | — | 40-f4-c9-51-57-26 | só ARP (sem ping) | — |
| 192.168.100.87 | DESKTOP-9I03G60 | 64-1c-67-8a-f6-55 | local | 80, 139, 445, 3306, 4200 |
| 192.168.100.132 | DESKTOP-9I03G60 | — | local | adaptador Wi-Fi (desconectado) |

Observações:

- `192.168.100.132` é o endereço antigo do adaptador Wi-Fi da própria máquina (desconectado);
  não é outro computador.
- `192.168.100.3` e `192.168.100.6` não respondem nas portas comuns: são candidatos a
  estações/PDV desligados ou sem serviço exposto. Repetir a descoberta com as estações ligadas.
- O DNS reverso devolve `host.docker.internal` para o IP local (entrada do arquivo `hosts`),
  por isso o script identifica a máquina como `DESKTOP-9I03G60 (esta maquina)`.

## 2. Diagnóstico dos serviços

| Serviço | Porta | Escuta atual | Situação para a rede local |
|---|---|---|---|
| Agilium Manager API (.NET) | 5179 | somente `localhost` | **bloqueado** para outras máquinas |
| Agilium PDV API (.NET) | 5154 | não está em execução | precisa subir com perfil `lan` |
| Manager web (Angular dev) | 4200 | `0.0.0.0` | acessível via `http://192.168.100.87:4200` (proxy `/api/v1` funciona) |
| PDV web (Angular dev) | 4201 | não está em execução | sobe com `--host 0.0.0.0` (já configurado no `angular.json`) |
| MySQL 5.7 (banco legado) | 3306 | `*` (todas as interfaces) | acessível, mas **bloqueado pelo firewall** |
| Compartilhamento de arquivos | 445/139 | ativo | já disponível na LAN |

Firewall do Windows: perfis Domain/Private/Public habilitados, sem nenhuma regra
de entrada para 5179, 5154, 4200, 4201 ou 3306.

Banco: `bind_address = *`, `port = 3306`. Usuários existentes: `agilium@%` (aceita
conexão remota) e `root@localhost` (somente local). Não é necessário criar usuário novo.

## 3. Configuração necessária (executar uma vez, como Administrador)

### 3.1. Categoria de rede e firewall

```powershell
# PowerShell como Administrador
cd C:\Agilium.Backend\infrastructure\lan
.\configurar-rede-local.ps1
```

O script executa:

1. `Set-NetConnectionProfile -NetworkCategory Private` na conexão ativa
   (recomendado para redes confiáveis de casa/escritório; sem isso o perfil Público aplica
   regras mais restritivas).
2. Cria regras de entrada TCP com `-RemoteAddress LocalSubnet -Profile Private` para
   5179 (Manager API), 5154 (PDV API), 4200 e 4201 (webs) e 3306 (MySQL), com os nomes
   `Agilium-LAN-TCP-<porta>`.

Para remover: `.\configurar-rede-local.ps1 -Remove`.

Equivalente manual (caso prefira sem o script):

```powershell
Set-NetConnectionProfile -InterfaceAlias Ethernet -NetworkCategory Private
New-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-5179' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 5179 -RemoteAddress LocalSubnet -Profile Private
New-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-5154' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 5154 -RemoteAddress LocalSubnet -Profile Private
New-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-4200' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 4200 -RemoteAddress LocalSubnet -Profile Private
New-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-4201' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 4201 -RemoteAddress LocalSubnet -Profile Private
New-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-3306' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 3306 -RemoteAddress LocalSubnet -Profile Private
```

### 3.2. Perfis `lan` das APIs

Foram adicionados perfis `lan` (escuta em `0.0.0.0`) em:

- `Agilium.Backend\Agilium.Manager.API\Properties\launchSettings.json`
  (`lan` → `http://0.0.0.0:5179`)
- `Agilium.Backend\Agilium.PDV.API\Properties\launchSettings.json`
  (`lan` → `http://0.0.0.0:5154`)

O perfil `http` continua preso a `localhost`, então o uso local não muda.

```powershell
cd C:\Agilium.Backend\Agilium.Manager.API
dotnet run --launch-profile lan          # http://0.0.0.0:5179

cd C:\Agilium.Backend\Agilium.PDV.API
dotnet run --launch-profile lan          # http://0.0.0.0:5154
```

Configuração pendente no PDV API: o `appsettings.Development.json` do PDV **não** tem
`ConnectionStrings:LegacyMySql` nem `Jwt:SigningKey`. Antes de atender estações, crie o
arquivo local (não versionado) com as mesmas chaves usadas no Manager:

```json
{
  "ConnectionStrings": {
    "LegacyMySql": "Server=localhost;Database=happybirthday;Uid=agilium;port=3306;password=<senha>;"
  },
  "Jwt": { "SigningKey": "<chave-de-32-ou-mais-caracteres>" },
  "LegacyAuthentication": { "LicenseValidationEnabled": false }
}
```

Alternativa por variáveis de ambiente (sem gravar arquivo):
`AGILIUM_LEGACY_MYSQL_CONNECTION_STRING` e `AGILIUM_JWT_SIGNING_KEY`.

### 3.3. Frontends

Os dois Angular já sobem em `0.0.0.0` (`angular.json` → `serve.host`): Manager na 4200 e
PDV na 4201. O `proxy.conf.json` aponta para `localhost`, o que funciona porque o proxy
roda na própria máquina servidora:

```powershell
cd C:\Agilium.Frontend\agilium-manager; npx ng serve --configuration development --port 4200
cd C:\Agilium.Frontend\agilium-pdv;     npx ng serve --configuration development --port 4201
```

Teste já realizado: `http://192.168.100.87:4200` responde 200 e o proxy
`/api/v1` devolve 200 a partir do IP da LAN.

## 4. Como as outras máquinas acessam

| Recurso | Endereço |
|---|---|
| Manager (gestão) | `http://192.168.100.87:4200` |
| PDV (frente de loja) | `http://192.168.100.87:4201` |
| Manager API (direto) | `http://192.168.100.87:5179/api/v1/info` |
| PDV API (direto) | `http://192.168.100.87:5154/api/v1/...` |
| MySQL (ferramentas) | `192.168.100.87:3306`, banco `happybirthday`, usuário `agilium` |

O frontend web não precisa de CORS porque consome o próprio dev server (mesma origem).
Se alguma estação chamar a API direto do navegador, será preciso liberar a origem dela
(`WithOrigins` em `Program.cs` de cada API) — hoje apenas `http://localhost:4200`
(Manager) e `http://localhost:4201` (PDV).

Recomendações nas estações:

- Reservar o IP do servidor no roteador (DHCP estático para `192.168.100.87`) ou criar
  entrada no arquivo `hosts` das estações (`192.168.100.87 agilium-servidor`).
- Abrir os atalhos das estações já com o IP/hostname do servidor.
- Antivírus de terceiros na estação/servidor pode bloquear 5154/5179/3306 mesmo com o
  firewall do Windows liberado — validar antes de culpar a configuração.

## 5. Verificação

```powershell
# No servidor
.\descobrir-maquinas.ps1
Get-NetTCPConnection -State Listen | Where-Object LocalPort -in 5179,5154,4200,4201,3306 | Select LocalAddress,LocalPort
Test-NetConnection -ComputerName 192.168.100.87 -Port 5179

# Em outra máquina da rede
Test-NetConnection 192.168.100.87 -Port 4200
curl http://192.168.100.87:5179/api/v1/info
```

Resultado esperado: `TcpTestSucceeded : True` para as portas liberadas e o JSON
`{"application":"Agilium.Manager.API",...}` na chamada de info.

## 6. Segurança e limites

- As regras de firewall são restritas a `LocalSubnet` e ao perfil `Private`; não há
  exposição para a internet.
- A porta 3306 só deve ficar liberada se realmente houver ferramenta de banco em outra
  máquina; caso contrário, remova apenas essa regra:
  `Remove-NetFirewallRule -DisplayName 'Agilium-LAN-TCP-3306'`.
- O token JWT das estações tem validade curta (15 min) e é emitido pelo próprio servidor;
  nenhuma chave deve ser copiada para as estações.
- `root@localhost` continua local; o acesso remoto usa `agilium@%` — trocar a senha se a
  rede tiver dispositivos de terceiros.
- Este é um ambiente de desenvolvimento: os webs são servidores de desenvolvimento
  (`ng serve`). Para uso definitivo, publicar os builds (`dist/`) atrás de um servidor
  estável (IIS/Nginx) ou da infraestrutura Docker.
- Para acesso **fora da rede local** (pela internet), use o túnel de desenvolvimento
  descrito em [TUNEL_DEV.md](TUNEL_DEV.md); não há necessidade de abrir portas no roteador.

## 7. Scripts entregues

| Arquivo | Finalidade |
|---|---|
| `C:\Agilium.Backend\infrastructure\lan\descobrir-maquinas.ps1` | Descoberta somente leitura das máquinas da sub-rede (ping + ARP + nome + portas) |
| `C:\Agilium.Backend\infrastructure\lan\configurar-rede-local.ps1` | Define a rede como Privada e cria/remove as regras de firewall do Agilium (requer Administrador) |
| `C:\Agilium.Backend\infrastructure\tunnel\iniciar-tunel.ps1` | Abre o túnel de desenvolvimento (Cloudflare Quick Tunnel) para um serviço do Agilium |
| `C:\Agilium.Backend\infrastructure\tunnel\parar-tunel.ps1` | Encerra os túneis de desenvolvimento ativos |
| `C:\Agilium.Backend\infrastructure\tunnel\tunel-status.ps1` | Lista túneis ativos e, com `-Testar`, chama a URL pública |
