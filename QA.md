# KR-67 Ifrit Family v0.1 · KR-67U integrado

O único arquivo necessário da família é KR-67-Ifrit-Family.zip. Os testes foram feitos em instalações privadas de Nuclear Option 0.34.6, com BepInEx 5 e Blueprinter 2.1.2. O KR-67U usa o próprio assento do Ifrit e os sistemas de voo, câmera e conexão integrados em Kr67U.dll 0.1.1.

## Testes de voo do KR-67U

| Perfil | Registro e voo | Resultado |
| --- | --- | --- |
| Apenas a família KR-67 e as dependências básicas | Ausência do plugin FS-20 e do FQ-20A confirmada | 6 de 6 |
| Junto da FS-20 Vortex Family 0.7.7 e do Ifrit FCS 2.0.5 | KR-67U e FQ-20A registrados juntos | 6 de 6 |

Os dois voos cobriram registro e preço, visão remota e comandos, câmera no assento, troca de controle com a IA durante interferência e recuperação do sinal, saída com a aeronave intacta e estados de dano. A checagem de convivência exercitou o KR-67U. Ela não substitui um teste completo das aeronaves da família FS-20.

## Distribuição e regressão

- O ZIP reúne 35 arquivos. Os hashes das quatro DLLs recompiladas dos fontes coincidem com os arquivos do pacote.
- O motor do NOMM extraiu, mesclou e reconheceu a versão 0.1.0 como ativa e identificada em uma pasta isolada. Os arquivos conferem com o ZIP. A interface do gerenciador e o catálogo público ficaram fora do teste.
- Em dois processos locais, o seletor exibiu o A original e cinco variantes, com uma entrada do U em cada cliente. Passaram 211 verificações no hangar do KRB-67B em 1080p e 328 no ciclo da dupla do KR-67B em 720p. O servidor privado da Steam autenticou um cliente e confirmou fila e cancelamento nos dois Bs.
- Os registros em qa.json identificam os cenários e os hashes desta revisão. Os resultados anteriores ao U integrado não entram na contagem.

## Limites

A validação Steam usa um cliente autenticado e um servidor privado na mesma máquina. O voo com dois jogadores em computadores diferentes, a latência de internet e a perda de pacotes ainda exigem validação. As permissões aplicáveis aos recursos derivados do jogo devem ser conferidas antes da publicação.

