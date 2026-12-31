# Túnel de desenvolvimento (Cloudflare Quick Tunnel)

Publica um serviço local do Agilium em uma URL HTTPS temporária
(`https://<aleatorio>.trycloudflare.com`) para acesso a partir de outras máquinas
pela internet. Uso **somente de desenvolvimento/homologação**.

## Uso

```powershell
cd C:\Agilium.Backend\infrastructure\tunnel

.\iniciar-tunel.ps1 -Servico manager-api   # http://localhost:5179
.\tunel-status.ps1 -Testar                 # lista tuneis e testa a URL publica
.\parar-tunel.ps1 -Servico manager-api     # encerra o tunel
```

Serviços: `manager-api` (5179), `pdv-api` (5154), `manager-web` (4200),
`pdv-web` (4201), `custom` (com `-Porta`).

## Observações

- `cloudflared.exe` é baixado automaticamente para `%LOCALAPPDATA%\Agilium\tools\cloudflared.exe`
  se não estiver no `PATH` (use `-NaoBaixar` para impedir).
- O script grava estado/logs em `.runtime/` (ignorado pelo Git).
- A URL muda a cada execução; encerre o túnel quando terminar.
- Documentação completa: `C:\Agilium.Backend\docs\planejamento-nova-arquitetura\infrastructure\TUNEL_DEV.md`.
