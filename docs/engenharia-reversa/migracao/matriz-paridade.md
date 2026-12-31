# Matriz de paridade

| Capacidade | Manager | PDV | Evidencia | Criterio inicial |
|---|---|---|---|---|
| Inicializacao unica instancia | Sim | Sim | DPR | Mesmo bloqueio |
| Configuracao banco INI | Sim | Sim | Tmodprinc | Preservar configuracao ou substituir por contrato seguro |
| Cadastro completo | Sim | Parcial | DPR | Paridade funcional |
| Venda | Consultas/listagem | Operacao completa | untVenda/untLstVenda | Sequencia e totais iguais |
| Pagamento | Nao confirmado | Completo | untPagamento | Todas formas, troco e parcelas |
| Caixa | Mov/fechamento | Mov/fechamento | Formulario comum/PDV | Totais e sangria/suprimento |
| Fiscal NFC-e | Emissao/consulta | Emissao/consulta | DM fiscal | XML, chave, status e contingencia |
| Gaveta | Referencia | Operacional | DM gaveta | Hardware por configuracao PDV |
| Balanca | Nao confirmada | Campos na venda | untVenda | Protocolo serial a validar |
| Permissoes | Completa por areas/tags | Solicitacao de permissoes | untmodprinc/solicita | Matriz de autorizacao equivalente |
