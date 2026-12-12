# KR-67 Ifrit Family v0.1 · verificação de 12/12/2026

**Resultado local** — candidato a pré-release para Nuclear Option 0.34.6. A tripulação pela internet em máquinas diferentes permanece experimental.

| Cenário | Resultado |
| --- | --- |
| Pacote | CRC, caminhos e hashes dos 33 arquivos principais conferidos. As quatro DLLs recompiladas dos fontes exportados coincidiram byte a byte, incluindo a do complemento. |
| NOMM | Extração, mesclagem e reconhecimento pelo motor do gerenciador em pasta isolada. Versão 0.1.0, ativa e identificada. A importação pela interface e o catálogo público ficaram fora deste teste. |
| Hangar | KR-67B e KRB-67B em 1920×1080. Pareamento, cancelamento, nova seleção, entrada automática no banco traseiro e autoridade do piloto. |
| MFD | Em 1280×720 e 1920×1080, as quatro setas responderam no centro, no pixel inteiro e nos 72 vértices avaliados por rodada. Foram usados cliques projetados, sequência simulada de Alt, teclado mapeado e retorno da câmera. |
| Voo solo | Decolagem com IA nos dois Bs, três telas azuis na perda do nariz, três telas apagadas na soltura e IA em voo após saída do WSO. |
| Dupla em rede local | Dois processos com autenticação por UDP no mesmo computador. Ejeção em dupla, dois nomes separados na ejeção, perda agrupada e liberação de vaga após desconexão do operador sem sair pelo menu. |
| Steam | Servidor privado, um cliente autenticado na mesma máquina, fila e cancelamento em ambos os Bs. |
| KR-67U | Com FS-20 0.7.7 e Ifrit FCS 2.0.5, o U apareceu como sexta opção. O voo separado verificou câmera, interrupção e retorno do controle, saída do operador e danos. |

O total de 1.782 verificações é a soma dos contadores da bancada em nove sessões com repetições. Os seis resultados do voo específico do U e o teste Steam são contabilizados à parte. O arquivo qa.json discrimina as sessões.

Uma primeira tentativa com a DLL do FS-20 isolada falhou ao registrar o FQ-20A. A bancada foi corrigida para incluir BuiltinPaints. Na repetição completa, os logs não registraram exceções ou erros dos plugins. Houve avisos de cache inicial do Blueprinter, integrações opcionais ausentes e conexão ao Discord.

## Validação ainda necessária para a dupla online

Em dois computadores com contas Steam diferentes, use a mesma versão em uma sessão privada. Em cada B, teste os dois sentidos de entrada na fila, troca de papéis, cancelamento, entrada no voo, voz e controles locais sem comandos cruzados, desconexão inesperada, retorno à vaga, ejeção individual e em dupla. Registre a duração e o comportamento com latência, a sequência dos eventos nos dois clientes e os logs do servidor sem credenciais ou identificadores pessoais. O voo prolongado e a perda de pacotes não foram reproduzidos nesta rodada. A distribuição de recursos derivados requer conferir as permissões aplicáveis antes da publicação.
