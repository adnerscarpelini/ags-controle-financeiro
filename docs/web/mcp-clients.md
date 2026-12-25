# Configuração de clientes CLI para o MCP do AGS (#205, #206, #207)

Todos os exemplos abaixo usam **escopo pessoal**, **variáveis de ambiente** (nunca segredo literal em arquivo versionado) e o certificado HTTPS confiável da instalação privada (`ags-finance.crt`). Nunca desative verificação TLS.

## 1. Preparar a variável de ambiente

Defina uma variável exclusiva para cada máquina/cliente com a credencial copiada uma única vez em `/configuracoes/mcp`:

```bash
# Linux / macOS
export AGS_MCP_TOKEN="ags_mcp_SEU_TOKEN_AQUI"
```

```powershell
# Windows (PowerShell)
$env:AGS_MCP_TOKEN = "ags_mcp_SEU_TOKEN_AQUI"
```

## 2. Codex CLI (#205)

Adicione ao seu arquivo pessoal `~/.codex/config.toml`:

```toml
[mcp_servers.ags_finance]
url = "https://ags-privado.exemplo.local:5280/mcp"
bearer_token_env_var = "AGS_MCP_TOKEN"
```

- Reinicie a sessão do Codex CLI após editar `config.toml` ou trocar `AGS_MCP_TOKEN`.
- Para remover o acesso, apague o bloco `[mcp_servers.ags_finance]` e revogue a conexão em `/configuracoes/mcp`.

## 3. Gemini CLI (#206)

Adicione ao seu arquivo pessoal `~/.gemini/settings.json`:

```json
{
  "mcpServers": {
    "ags_finance": {
      "httpUrl": "https://ags-privado.exemplo.local:5280/mcp",
      "headers": {
        "Authorization": "Bearer ${AGS_MCP_TOKEN}"
      }
    }
  }
}
```

- Garanta que `AGS_MCP_TOKEN` esteja exportada no shell antes de abrir o Gemini CLI.
- Se a variável estiver vazia ou revogada, o endpoint responde `401` sem redirecionar para login.

## 4. Cliente de terminal HTTP por JSON (`mcp add-json` / `/mcp`) (#207)

Registre no escopo pessoal usando cabeçalho HTTP com expansão de variável:

```bash
claude mcp add-json ags-finance '{
  "type": "http",
  "url": "https://ags-privado.exemplo.local:5280/mcp",
  "headers": {
    "Authorization": "Bearer ${AGS_MCP_TOKEN}"
  }
}'
```

- Conferir descoberta: execute `/mcp` na sessão e confirme que apenas as ferramentas autorizadas para essa conexão aparecem.
- Troca de credencial: revogue a conexão antiga em `/configuracoes/mcp`, crie uma nova, atualize `AGS_MCP_TOKEN` e reinicie o cliente.

## Diagnóstico

- **Erro TLS / certificado:** instale `ags-finance.crt` no repositório confiável do sistema (e `NODE_EXTRA_CA_CERTS` quando o cliente usar Node.js).
- **`401 Unauthorized`:** variável vazia, token expirado/revogado, senha do usuário alterada, backup restaurado ou MCP desligado.
- **`403 Forbidden`:** acesso fora de HTTPS, `Host` ou `Origin` não autorizado.
- **Ferramenta ausente:** ative a permissão correspondente em `/configuracoes/mcp` e redescubra o catálogo.
