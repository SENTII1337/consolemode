# Roteiro de testes manuais

Tudo aqui precisa de hardware ou de olho humano e **não é coberto pelos testes automáticos** (`dotnet test`). Marque `[x]` e anote o resultado. Quando algo falhar, abra uma issue com o formulário de feedback (`consolemode://` não precisa; o botão de feedback já preenche o ambiente).

Como testar em build de desenvolvimento: `dotnet build src/ConsoleMode -c Debug -r win-x64` e rode `src/ConsoleMode/bin/Debug/net8.0-windows10.0.19041.0/win-x64/ConsoleMode.exe`. Os dados ficam em `ConsoleMode_Data` ao lado do exe (`config.json`, `consolemode.log`).

> **Desde a 1.7.0 o app só tem a interface Console.** Itens antigos deste roteiro que falam da interface Desktop, de "Ajustes" ou do "modo PC" valem para a aba **Sistema** (ou não se aplicam mais, como o botão "Modo desktop" e a opção Interface). O roteiro da interface única e do tour está em "Interface única e tour guiado", no fim.

## Sessões Windows, atalhos GOG e mouse pelo controle

- [ ] Entre em duas contas Windows e mantenha Steam aberto nas duas. Confirme que cada instância reconhece somente os processos de sua sessão.
- [ ] Bloqueie a conta durante uma partida e durante a preparação do TV. A conta inativa não deve enviar comandos, mudar o áudio nem restaurar telas. Volte e confira o estado e os arquivos de recuperação.
- [ ] Troque de conta enquanto uma restauração está em andamento. Etapas seguintes devem ser interrompidas, com o diário preservado quando a restauração estiver incompleta.
- [ ] Use uma cópia portátil compartilhada. Confira pastas distintas em ConsoleMode_Data/users, nenhuma importação do diário do outro usuário e preservação dos arquivos originais.
- [ ] Confira o pipe específico do usuário e da sessão. status pode consultar o estado. start, stop e show devem retornar session_inactive enquanto a sessão estiver bloqueada.
- [ ] Conecte Xbox e DualSense. Mova um pad e pressione a confirmação no outro. O segundo pad não deve clicar. Desconecte o pad durante um clique e durante um arrasto. Nenhum clique deve ser concluído por outro pad.
- [ ] Abra e feche o menu segurando o atalho. Solte os controles antes de navegar. Confira PS / Guide, Create + △ e o equivalente Xbox com Steam Input ligado e desligado, na tela inteira exclusiva e sem bordas.
- [ ] Importe um atalho de jogo existente e confira o nome, argumentos e pasta de trabalho. Recuse ou simule uma falha de gravação. Nenhum registro parcial deve ser mantido.
- [ ] Inicie Cyberpunk 2077 e The Witcher 3 com Galaxy aberto e fechado. Confira o processo real, os modos de renderização disponíveis, a sincronização na nuvem, os mods e a volta à biblioteca. Não marque configurações não testadas.
- [ ] Com o mouse automático ligado, use o iniciador, passe para o jogo e abra outra janela. A entrada deve parar imediatamente quando o HWND autorizado perde o foco. Confira também Alt+Tab e o menu Steam.
- [ ] Abra um aplicativo de teste elevado. Se o Windows recusar SendInput, a opção deve pausar e mostrar uma mensagem localizada. Não mude UAC para realizar a prova.
- [ ] Registre separadamente USB, Bluetooth e adaptador Xbox, com versão do Windows, pad e configuração de Steam Input. A compilação e os testes de lógica não substituem esta lista.

## Busca nos ajustes

- [ ] Em Sistema, use ↑ na primeira categoria para chegar à busca. Cancele e confira se o foco volta à busca. Abra um resultado com o controle ou teclado e pressione ← para voltar à categoria correta.

## Regressão dos ajustes da versão 1.7.4

- [ ] Abra o painel com **Create + △** ou **View + Y**. Confira se a opção de vídeo aparece apenas para a tela ativa e se a lista mostra os modos atuais, inclusive taxas fracionárias. Feche o painel durante a leitura e abra novamente. A leitura anterior não deve alterar o novo painel.
- [ ] Desconecte a TV ou o fone depois de abrir o painel e antes de abrir ou confirmar a lista. A opção indisponível não pode atuar sobre outro dispositivo. Reconecte e confira a lista atualizada.
- [ ] Abra o menu fora da sessão e confirme que ele não oferece os controles de FPS. Durante a sessão, abra o menu completo, confira o contador e o limitador e use o tour com **Y / △**. Repita sem o utilitário de limite na cópia de teste. O contador continua disponível com o RTSS instalado.
- [ ] Troque de um controle Xbox para um PlayStation durante o uso do menu e depois faça o caminho inverso. Confira **A / ✕** na dica do mouse e no tour. Repita com a seleção manual do tipo de controle. Troque o idioma e confira com o Narrador se a descrição da bateria muda imediatamente, com e sem carregamento.
- [ ] Inicie uma sessão pela TV, volte ao jogo, abra e feche o painel várias vezes e restaure a mesa. Confira os atalhos, a resposta do controle, a entrada HDMI e a restauração das telas e do áudio.

Use uma cópia portátil com dados de teste. Feche outras instâncias antes de abrir essa cópia. Anote os valores iniciais e restaure os ajustes do Windows ao terminar.

- [ ] Com a TV e dois monitores, marque um monitor para desligar e outro para manter ligado. Retire **Jogar aqui** da TV e atualize a lista. Abra o app de novo. As funções devem permanecer e a sessão só deve iniciar após selecionar a tela de jogo. Repita simulando uma leitura temporária sem telas.
- [ ] Selecione o Playnite portátil. Desconecte a unidade com o programa fechado, atualize, altere o HDR e reinicie o app. A escolha continua sendo Playnite. Tentar iniciar informa o caminho ausente antes de alterar as telas. Reconecte, atualize e inicie novamente.
- [ ] Em **Sessão** e **Sistema**, abra o limite personalizado com 117 FPS salvos. Apague o valor, digite letras e depois 165. Cancelar mantém 117. Salvar 165 mostra o número nas duas abas. Confira foco, teclado, controle, B e Esc. No painel da sessão, mude para 60 e volte a 165.
- [ ] Com RTSS disponível e sem CLI na cópia de teste, confirme que o contador funciona, que o perfil não oferece novos limites e que editar outro campo preserva um limite anterior. Com a CLI funcional, comece com 75 FPS no RTSS e sem limite de sessão aplicado. Use **Sem limite** no perfil. Verifique a suspensão durante o jogo e a volta a 75 ao sair. Repita com um ajuste externo durante o jogo.
- [ ] Configure endereços de teste distintos para Samsung e Android TV. Alterne entre ambos e a opção desativada. Reinicie e confirme endereços, identidade da Samsung e HDMI manual. Refaça o assistente com a Samsung desmarcada e confirme que o Android TV continua ativo.
- [ ] Simule uma resposta incompleta da mesma TV, uma TV diferente no mesmo IP e uma configuração alterada fora do app. Só a mesma TV pode herdar dados ausentes. Uma falha ao gravar não pode exibir confirmação de gravação. Compare o resumo de HDMI manual com o automático. Use o teste da TV apenas no aparelho escolhido.
- [ ] Com DualSense por USB e Bluetooth, use PS sozinho e depois uma combinação. O toque curto só se aplica a PS sozinho. Remova a atribuição e desligue a opção para recuperar o atalho da Game Bar. Repita com Xbox Guide e confira a dica com a Steam aberta e fechada.
- [ ] Num ambiente de teste com gravação negada, tente ativar o início com o Windows e o toque curto. Confira o aviso, os valores das opções e a ausência de mudanças após reabrir. Troque o idioma com opções ligadas e desligadas e verifique as linhas sem precisar alterná-las.
- [ ] No menu nativo em 1080p e 4K, percorra os controles com o teclado e o controle. Abra os atalhos e mude o idioma. A edição das funções das telas, o assistente e os testes da TV devem ficar desabilitados. Confirme o retorno do foco e das ações após voltar ao PC.
- [ ] Simule uma versão disponível, outra mais nova, uma resposta vazia e uma falha de rede. Compare o número em Sistema e no aviso. Pule uma versão e confira a busca manual. Numa instalação estável, desative as betas durante a consulta e depois do aviso. Nenhuma beta deve ficar disponível para instalação.

## Interrupção do início e perda de sinal

- [ ] Iniciar com a TV em espera. Durante a descoberta, autorização, ativação do HDMI e confirmação, testar separadamente Esc na janela, Cancelar, a bandeja, o atalho de retorno do controle e Ctrl+Alt+Shift+R. Repetir o pedido. Conferir um único retorno, sem abrir o jogo depois do cancelamento.
- [ ] Com o atalho de emergência já ocupado em outro aplicativo, verificar a alternativa da bandeja. No menu completo, conferir a instrução inteira no botão de voltar ao PC em alemão, francês e russo, inclusive a 200% de escala. Confirmar que a combinação fica livre no desktop após restaurar.
- [ ] Suspender e retomar com HDMI ligado. Bloquear e desbloquear o Windows. Aguardar uma troca de modo temporária. Nenhum desses eventos deve oferecer o menu de recuperação quando a TV voltar a tempo.
- [ ] Desligar o HDMI com um monitor do PC disponível. Após duas leituras estáveis, conferir o menu de retorno no monitor, sem oferecer ajustes de imagem do TV ali. Reconectar e abrir de novo. Repetir com a bandeja e sem a tela principal original.
- [ ] Encerrar o launcher de teste antes da primeira janela. Após 90 s e duas ausências, verificar a volta ao menu nativo ou ao PC. Repetir durante uma atualização demorada com o processo ainda presente.
- [ ] Interromper a cópia de teste do Console Mode após salvar o diário. No próximo início conferir recuperação e, simulando falha persistente, botão de restauração na tela inicial após duas tentativas automáticas.

## Áudio e diagnóstico local

- [ ] Definir alto-falantes e um fone de comunicação no PC. Entrar na TV com áudio HDMI. Alterar só a saída de comunicação no Windows, sem desconectar o HDMI. Sair da sessão e verificar cada função. Repetir com perfil e após recuperação. Testar com duas saídas ativas de mesmo nome e identificadores diferentes.
- [ ] Em uma cópia portátil de teste, simular interrupção entre a primeira e a segunda função de áudio. Recuperar os padrões por função, mantendo uma terceira saída escolhida manualmente. Sem a leitura do padrão inicial, não oferecer troca automática. Sem gravação do diário, não iniciar a troca.
- [ ] Desconectar o HDMI durante a sessão. A troca automática do Windows não deve ser interpretada como escolha manual. Verificar os padrões originais e a cópia pendente se faltar uma saída.
- [ ] Em Sistema, copiar e salvar dois relatórios após eventos diferentes. Cancelar o seletor e conferir o log e o TXT com dados de teste. Verificar a ausência de tokens e do nome de usuário em caminhos do perfil. Incluir nomes fictícios com apóstrofo e registros antigos de aplicativos personalizados, atalhos, arquivos da área de trabalho e pastas do OneDrive empresarial.

## Navegação principal e lançadores

- [ ] Em Sistema, conferir se o rodapé mostra X ou Quadrado para buscar ajustes e Y ou Triângulo para voltar ao Início. A dica de jogar deve sumir. Abrir o aviso de atualização e conferir que não aparecem atalhos bloqueados. Voltar ao Início e conferir o atalho para jogar quando disponível.
- [ ] Procurar Playnite em Sistema. Conferir os nomes de seleção do executável e de limpeza do caminho. Cancelar o seletor, selecionar um arquivo válido e limpar o caminho. A tecla de apagar toda a consulta da busca só limpa o texto.
- [ ] No monitor e na TV, conferir a ordem Início → Sessão → Sistema com LB/RB, L1/R1, Page Up/Page Down e mouse. Nas pontas, verificar que o foco não cai em uma aba vazia.
- [ ] Abrir o menu principal pela bandeja e pelo controle. No tutorial e nos sete idiomas, conferir que não aparecem a aba Biblioteca, a grade de jogos, a pesquisa de jogos ou a escolha de página inicial.
- [ ] Em 1080p e 4K, com escala de 100%, 150% e 200%, conferir nomes longos, foco visível, rolagem e retorno aos itens Perfis por jogo e Histórico de partidas após fechar os diálogos.
- [ ] Abrir um jogo pelo Big Picture e um pelo Playnite, retornar ao menu nativo e depois à mesa. Verificar os atalhos dos iniciadores, a janela do jogo no alternador e a restauração do monitor e do áudio.
- [ ] Com jogos em duas unidades, desconectar uma delas. Testar a identificação de um jogo da outra unidade e conferir a troca de janelas sem abrir um jogo novo.

## Ajustes rápidos e janelas de jogos

- [ ] Em uma sessão real, abrir pelo atalho e alternar com LB/RB, L1/R1, F2 e o botão do painel. Conferir foco, locução, rolagem e bateria. B ou Esc volta ao painel compacto se ele for a raiz. No menu aberto pela bandeja, B ou Esc nos ajustes rápidos volta ao menu completo. O tour sempre usa o menu completo.
- [ ] Testar sem RTSS, sem dispositivo de áudio, em tela SDR e com a TV desconectada. Os ajustes rápidos devem ocultar os controles indisponíveis. O menu de recuperação deve manter a volta ao PC. Testar volume zero, mudo e troca de saída com dois dispositivos de nomes iguais.
- [ ] Deixar dois jogos e um editor abertos. O painel compacto deve ocultar a grade de janelas. Abrir o menu pela bandeja e alternar para ajustes rápidos. Conferir ali as janelas de jogos reconhecidos, sem permitir fechá-las com X ou Delete. Conferir todas as janelas no menu completo.
- [ ] Troque de jogo com A, reabra o menu e volte à janela anterior. Teste RDR2 com o launcher em primeiro plano. Feche um jogo depois de listar as janelas e confira o aviso, sem ativar outro processo ou alterar a configuração da sessão.
- [ ] Desconecte o controle durante um ajuste. Reconecte segurando A, solte e navegue novamente. Verifique que não há ativação inesperada e que o teclado continua funcional.

## Preparação de cada Samsung e diagnóstico

- [ ] Com duas TVs, selecione a Q77D, configure três envios e 30 segundos, escolha HDMI 4 e teste. Na outra TV use um envio e detecção automática. Alterne entre elas e reinicie o aplicativo. Confira opções independentes e o comando HDMI real.
- [ ] Troque o IP por DHCP, mantenha a identidade e confira o reaproveitamento da autorização. Com outro aparelho no IP antigo, identidade ambígua, MAC inválido ou endereço diferente sem identidade, não deve ser escolhido outro aparelho.
- [ ] Interrompa a busca e o teste enquanto aguarda autorização e confirmação. Simule IP Remote indisponível, firmware sem seleção, redefinição TLS após ligar e resposta atrasada. Confira o último estágio na interface e no relatório, sem token ou conteúdo das requisições.
- [ ] Teste sem IP, com HDMI sem EDID e com a entrada manual incorreta. O envio WoL sozinho não comprova que a TV ligou. Uma falha de confirmação de entrada não deve esconder os monitores de trabalho.
- [ ] Volte a Android TV e confira que endereço, comandos, opção de desligar e entrada HDMI permanecem independentes das preferências Samsung.

## Repouso experimental da Samsung

- [ ] Simular falha de restauração de HDR, RTSS ou energia e uma troca de monitor durante o retorno. Enquanto a mesa ou a tela principal continuar incerta, conferir que a TV fica ligada.

- [ ] Com a opção desativada, o teste, a saída da sessão e a recuperação de uma falha nunca devem desligar a TV. Ative apenas em um aparelho de teste com autorização do dono.
- [ ] Na Q77D, compare TV já ligada, despertada só por WoL e TV que responde powerOff, aceita powerOn e confirma ligada. Só o último caso pode enviar um único powerOff ao voltar ao PC, após confirmar o monitor principal de trabalho. Registre separadamente se o firmware confirma a leitura de volta.
- [ ] Teste outro HDMI selecionado no controle remoto, token recusado, certificado diferente, outro aparelho no IP antigo, TV não identificada, restauração parcial e PC sem outra tela ativa. A TV deve permanecer ligada em todos esses casos.
- [ ] Interrompa a preparação antes da confirmação de vídeo e reinicie o aplicativo com o diário pendente. Nenhum desses caminhos deve emitir uma ordem de repouso. Verifique que a opção do Android continua independente.

## Sistema → Ao entrar no modo console → Perfis por jogo

- [ ] Sem perfis, procurar o item e abrir as instruções com A ou ✕. Durante uma partida, salvar as opções em Perfil do jogo no menu da sessão. Voltar à lista e conferir o perfil.
- [ ] Com dois jogos de mesmo nome, editar o segundo e abrir o primeiro. Conferir os dados após reiniciar. Iniciar a exclusão, cancelar e depois confirmar. Somente o perfil escolhido deve ser removido.
- [ ] Usar o direcional e A ou ✕ em cada lista suspensa. B ou ○ deve fechar a lista antes de fechar o editor. Testar também o teclado e o mouse.
- [ ] Durante a leitura dos dispositivos, mudar de tela ou recarregar a configuração. Confirmar que uma resposta atrasada não edita outro perfil. Simular falha ao salvar em uma cópia e conferir que o perfil anterior continua visível.

- [ ] Abra um perfil antigo sem argumentos. Troque só a frequência, salve, reinicie e confirme que os demais campos e o programa de abertura padrão foram preservados.
- [ ] Compare herdar, HDR desligado e FPS sem limite. Com o dispositivo de áudio salvo desconectado, edite outra opção e confirme que a saída continua salva. Teste Redefinir seguido de Cancelar e depois de Salvar.
- [ ] Em uma cópia antiga, conferir que editar o perfil mantém os argumentos salvos e não os envia ao iniciador. Verificar separadamente os argumentos configurados para o aplicativo personalizado no Início.
- [ ] Abra um programa de mesmo nome em outra pasta. Nem ele nem um processo auxiliar devem receber o perfil da imagem original. Use também um iniciador com processo observado explícito e configure o jogo pelo menu da sessão.
- [ ] Com o jogo aberto, salve os valores atuais pelo menu e remova apenas uma substituição. Confira os argumentos preservados, o retorno à configuração anterior ao sair do jogo e a sincronização e restauração do RDR2.

## Confirmação de vídeo no menu e nos perfis

- [ ] Mude resolução, frequência e HDR pelo menu, dentro e fora da sessão. Teste A, B, Esc, 15 segundos sem resposta e o atalho de emergência. O menu deve pausar a navegação e reaparecer na área correta. Segurar A durante a troca não deve aceitar a confirmação.
- [ ] Feche o aplicativo de teste durante a confirmação fora da sessão. Reinicie com a mesma tela e confira a restauração. Com outra tela no mesmo número do Windows, a cópia deve permanecer pendente. Reconecte a original e tente novamente.
- [ ] Inicie um jogo com perfil de imagem, aceite ou recuse a troca e feche o jogo. Confira a frequência e o HDR originais. Troque manualmente resolução, limite e saída de áudio após aplicar o perfil. Esses valores devem permanecer ao sair do jogo.
- [ ] Desconecte o cabo durante a confirmação ou deixe o driver recusar a mudança. Confira a volta automática, o aviso de pendência se necessário e a recuperação do desktop em outra tela. Verifique a restauração de HDR e a cópia de RDR2 ao encerrar.

## Frequências do driver e retorno ao desktop

- [ ] Em uma tela ativa com 59,94 e 60 Hz, conferir as duas opções em Sessão, no menu e no perfil. Mudar o idioma sem mudar a escolha.
- [ ] Conferir que abrir e fechar o seletor preserva a preferência antiga de 60 Hz. Desligar a TV, reabrir a lista e verificar os sufixos de cache e estimativa.
- [ ] Testar cada frequência em uma tela de teste e confirmar a leitura em Tela avançada do Windows. Recusar uma troca, deixar outra expirar e conferir a volta exata.
- [ ] Sair da mesa 1080p a 240 Hz para a Samsung Q77D em 4K a 120 Hz, se o driver oferecer o modo. Conferir HDR e som por HDMI. Voltar e conferir a frequência original de cada tela, inclusive com renumeração.
- [ ] Remover o suporte ao modo durante a sessão. Conferir que o programa preserva a cópia e relata a recuperação incompleta, sem criar um modo personalizado.
- [ ] Conferir a recuperação de uma cópia anterior sem numerador e denominador.

## Histórico local de partidas

- [ ] Abrir uma configuração antiga sem histórico e jogar uma partida. Confirmar que não foi criado `library-history.json`.
- [ ] Em Sistema → Ao entrar no modo console → Histórico de partidas, marcar a opção e cancelar. Reabrir, ativar e salvar. Alternar entre um jogo Steam e um programa monitorado. Encerrar a sessão. Conferir ordem, data e duração.
- [ ] No menu da TV, desativar a gravação, voltar à mesa e reiniciar. Conferir o estado no botão e a preservação das partidas anteriores. Com mais de quatro registros, excluir o último da segunda página e conferir o retorno à página disponível.
- [ ] Simular falha de gravação em uma cópia. O estado mostrado, o gravador da sessão e a preferência no disco devem manter o valor anterior.
- [ ] Suspender o PC, perder a leitura do Steam ou iniciar por um atalho Playnite sem identificar o processo. Não contabilizar o intervalo sem confirmação.
- [ ] Com o contador do RTSS em modo detalhado, verificar as médias de CPU/GPU do PC somente se houver amostras. Repetir com o contador desligado. O histórico não deve iniciar o RTSS nem criar outro monitor de hardware.
- [ ] Excluir um registro e depois todos, testando cancelar em cada confirmação. Apagar durante uma partida e conferir que o trecho anterior não reaparece. Desativar a coleta e verificar que o histórico existente é mantido.
- [ ] Repetir em modo portátil e instalado. Verificar que o relatório de diagnóstico não inclui a lista de partidas.

## Reconexão e atalhos durante o teste

- [ ] Desligar o controle e reconectá-lo segurando A, PS ou Xbox. Conferir que uma confirmação ou o atalho curto só responde a um novo toque. Repetir com o acorde de saída.
- [ ] Manter um atalho no segundo controle e reconectar o primeiro. A duração deve pertencer ao mesmo dispositivo.
- [ ] Abrir Testar controle e usar os atalhos de Menu, Início e Visão de tarefas. Nenhum deve disparar. Fechar, soltar e pressionar novamente para conferir a retomada.
- [ ] Minimizar o teste, reativar a janela e sair com B. Repetir com Xbox e DualSense por cabo e sem fio.

## Identificação dos controles

- [ ] Em Testar controle, apertar botões alternadamente em um Xbox e um DualSense. Conferir a origem ativa, o retorno ao estado ocioso e o tipo de conexão informado pelo Windows.
- [ ] No mesmo modelo, comparar dois controles com cargas diferentes. Um nível sem identificador correspondente deve aparecer como fonte separada. Repetir com cabo, receptor, Bluetooth e emulação por Steam Input.
- [ ] Abrir uma cópia da configuração com atalhos repetidos, um acorde que inclui outro e um botão simples inválido. Conferir qual atalho ficou ativo e o motivo de cada descarte. Editar e repetir o teste.
- [ ] Copiar o diagnóstico em cada idioma e conferir que nenhum caminho pessoal ou identificador interno de dispositivo foi incluído.

## Início após a atualização

- [ ] Usar cópias com `startPage` igual a `library`, `favorites` e `home`. Abrir o app e voltar de uma partida no menu da TV. Todas devem chegar a Início.
- [ ] Alterar outro ajuste e reiniciar. Conferir o iniciador padrão, os perfis, o histórico, os favoritos e os atalhos salvos na configuração antiga. A nova interface não deve exibir uma grade de jogos.
- [ ] Conferir que os atalhos de iniciar e restaurar ainda agem diretamente e que o início na bandeja continua adiado até a abertura da janela.
- [ ] Simular recuperação pendente e configuração corrompida em uma cópia separada. A advertência deve continuar visível na página inicial.

## Busca sem teclado físico

- [ ] Em Sistema, abrir a pesquisa com X ou Quadrado, pelo botão e com Ctrl+F. Usar setas, A, B, Esc, teclado físico e o teclado na tela.
- [ ] Procurar “resolucao”, “dzwiek” em polonês e uma opção em russo. Conferir alternância de alfabetos, espaço, apagar e paginação. Repetir em todos os idiomas com 1080p e 4K.
- [ ] Selecionar um resultado de Sistema fora da categoria atual. Verificar rolagem até o controle e conferir que nenhuma ação ocorre até o próximo toque.
- [ ] Posicionar o cursor no meio do texto, substituir a seleção e apagar o caractere anterior. Testar acentos combinados, emojis e um campo no limite de 120 caracteres. Cancelar e conferir o foco no botão de busca acima das categorias.
- [ ] Procurar Perfis por jogo e Histórico de partidas nos sete idiomas, no monitor e no menu da TV. A busca deve localizar os itens mesmo com o histórico desativado e sem perfis.
- [ ] Checar que o atalho não age atrás de uma confirmação, tutorial ou captura de atalho.

## Interrupção na preparação

- [ ] Bloquear o Windows (Win+L) logo depois que as telas mudarem e antes de o launcher abrir. Ao desbloquear, a mesa deve voltar sozinha, uma única vez.
- [ ] Em uma sessão ativa, abrir um aviso do UAC, esperar alguns segundos e fechar sem clicar no Console Mode. Os atalhos do controle devem voltar em cerca de um segundo.
- [ ] Fechar o launcher com o aviso do UAC aberto e depois bloquear e desbloquear o Windows. A mesa deve voltar após o desbloqueio.
- [ ] Iniciar um aplicativo personalizado que pede administrador e aceitar o UAC. Registrar se a sessão continua ou volta à mesa.
- [ ] Iniciar com a janela visível e cancelar com Esc ou B/Círculo antes do fim da preparação. Conferir um único retorno. Durante a confirmação, usar apenas o comando da janela de confirmação.
- [ ] Verificar que Ctrl+Alt+Shift+R aparece na sessão quando disponível. Em uma máquina de teste onde outro programa já o utiliza, conferir a dica da bandeja e a preservação do atalho existente.
- [ ] Alterar HDR ou VRR depois de confirmar a mesma tela e frequência. A primeira sessão com a nova escolha solicita confirmação. Expirar o prazo e conferir o retorno.
- [ ] Iniciar pelo atalho com a janela oculta. Confirmar que o botão Cancelar não exibe nem ativa a janela principal.

## Plano de energia da sessão (experimental, opcional)

- [ ] Anotar o plano ativo com `powercfg /getactivescheme`. Atualizar com uma configuração antiga e abrir Sistema → Extras opcionais. Confirmar que o padrão não altera o plano ao iniciar e ao voltar.
- [ ] Em um PC de teste com dois ou mais planos existentes, escolher um plano diferente. Conferir a troca após confirmar a imagem e a volta ao plano anotado ao encerrar pelo menu e pelo atalho de emergência.
- [ ] Durante a sessão, mudar manualmente para um terceiro plano no Windows. Voltar à mesa e conferir que o Console Mode não desfez a escolha.
- [ ] Encerrar o processo de teste com o plano temporário em uso. Reabrir a mesma cópia e conferir a restauração. Quando o plano original estiver inacessível, conferir o aviso e a nova tentativa, sem bloquear a recuperação das telas.
- [ ] Em uma máquina com um só plano ou onde a política não permite trocá-lo, confirmar que a sessão continua. Escolher “Não alterar” para limpar uma seleção antiga indisponível. Nenhum plano deve ser criado, editado ou apagado.

## Limite de FPS alterado fora do aplicativo

- [ ] Em um ambiente de teste, anotar o limite global e a ativação do limitador no RTSS. Usar um limite de sessão e outro por jogo. Sem mudanças externas, conferir a volta ao limite da sessão e depois aos dois valores globais originais.
- [ ] Trocar manualmente o limite no RTSS com o jogo aberto. Encerrar o jogo e a sessão. Repetir alterando apenas a ativação do limitador. A escolha manual deve continuar em vigor.
- [ ] Após um ajuste manual no RTSS, escolher outro limite no menu do Console Mode. Encerrar o processo de teste e reabrir a mesma cópia. Conferir a recuperação da escolha manual mais recente.
- [ ] Com o auxiliar indisponível, verificar que a restauração fica pendente e que o aplicativo preserva a cópia original para nova tentativa.

## Abrir e fechar o menu várias vezes

- [ ] Com o Gerenciador de Tarefas aberto, adicione as colunas de memória privada e identificadores. Abra e feche o menu 40 vezes com a animação ligada. Registre os números a cada 10 ciclos e repita com a animação desligada. Verifique se o uso se estabiliza.
- [ ] Alterne entre o menu completo, o rápido, a lista de áudio, o passo a passo e a confirmação de fechar uma janela. Feche com B, Esc e Alt+F4 em rodadas separadas. A cada nova abertura verifique o foco na primeira opção, a rolagem, os atalhos e se cada toque executa a ação uma única vez.
- [ ] Mude a tela de jogo e a escala do Windows entre duas aberturas. Confira o tamanho do painel, o fundo, a primeira animação e se os cartões de janelas e as opções apontam para os itens atuais.
- [ ] No teste de confirmação de imagem, confira texto, contagem, moldura, botões e foco. Aceite uma vez, cancele outra e aguarde o tempo acabar. Volte ao menu e confirme que ele recebe o controle novamente. Repita com uma tela de confirmação fechada por Alt+F4.
- [ ] Confira que o aviso de atalho ou bateria desaparece sozinho sem roubar o foco e que o menu fechado não aparece em Alt+Tab. Saia pelo ícone da bandeja depois de abrir e fechar o menu. O processo deve terminar sem janela oculta pendente.

## Confirmação de imagem e recuperação da interface

- [ ] Trocar o monitor durante a validação de uma frequência inteira, inclusive com o mesmo número do Windows. O substituto não deve receber o modo da tela anterior.
- [ ] Em uma cópia de teste, interromper a gravação de uma mudança já confirmada no menu fora da sessão. Conferir a recuperação do modo salvo após reiniciar e a preservação de uma escolha manual diferente.

- [ ] Em uma configuração ainda não confirmada, validar com A/✕ e depois testar B/○ e o tempo esgotado. Apenas a confirmação explícita salva a configuração e abre o launcher.
- [ ] Durante a troca de modo, desconectar a TV antes da confirmação. Conferir que a janela não aparece em outro monitor e que a mesa volta sem abrir o jogo.
- [ ] Com o depurador, atrasar só a thread de interface por mais de 10 s antes de criar a confirmação. Soltar a thread e conferir a restauração, sem janela atrasada, cortinas presas ou exceção ao sair.
- [ ] Com a janela já aberta, atrasar a interface além do limite de resposta. Conferir que a janela fecha ao retomar e que não fica um controle navegando nela.

## Recuperação das configurações

- [ ] Em um perfil portátil de teste, alterar e salvar dois ajustes. Conferir que `config.json.bak` contém a versão anterior e que salvar de novo sem alterações preserva a cópia.
- [ ] Com o app fechado, truncar apenas o `config.json` de teste. Reabrir, conferir o aviso no idioma escolhido e confirmar a tela antes de jogar. Ao salvar, verificar a cópia íntegra e o arquivo `config.json.invalid-…`.
- [ ] Bloquear a leitura do arquivo de teste em outro editor. Verificar o aviso e a recusa de salvar sobre ele. Liberar e atualizar as configurações. Repetir com as duas cópias ilegíveis.

## Processos auxiliares

- [ ] Abrir Sistema → Controle e conferir a consulta de despertar. Com PowerShell restrito, esperar uma indicação de indisponibilidade sem bloquear o menu. Não alterar a política do Windows.
- [ ] Com RTSS instalado, verificar leitura e alteração do limite. Em um perfil de teste com o auxiliar sem resposta, confirmar que a restauração continua após o limite de tempo e não ficam processos auxiliares presos.

## Recuperação do limite do RTSS

- [ ] Anotar o limite global e o estado do limitador. Iniciar uma sessão, mudar o limite pelo menu e por um perfil, voltar ao PC e confirmar os dois valores originais. Repetir com o limitador inicialmente desativado.
- [ ] Interromper só o Console Mode durante uma sessão de teste. Deixar o auxiliar do RTSS indisponível e reabrir. Conferir o aviso, a volta das telas e a permanência de `backup_rtss_fps.json`.
- [ ] Disponibilizar o auxiliar e usar **Restaurar setup** na bandeja. A cópia deve desaparecer apenas após a leitura confirmar ambos os valores. Repetir reabrindo o app sem `session.json`.

## Memória e atividade do contador

- [ ] Em RTSS com e sem MSI Afterburner, alternar entre Externo, Desligado, Somente FPS e Detalhado. Conferir que outros clientes e seus textos permanecem intactos.
- [ ] Iniciar e encerrar o Afterburner enquanto o contador está visível. Verificar sobreposição, inclusive em 4K a 120 Hz, e se o OSD do Afterburner volta após a sessão.
- [ ] Fechar o RTSS durante uma leitura. Conferir que a sessão continua e a restauração não trava. Medir a atividade da thread do OSD com e sem o Afterburner.

## VRR após uma interrupção

- [ ] Registrar o estado inicial da opção VRR e das outras preferências gráficas do Windows. Repetir com VRR ligado, desligado e, se disponível, sem valor definido.
- [ ] Abrir uma sessão com VRR, alterar outra preferência gráfica pelo Windows, interromper somente o Console Mode e reabrir. Conferir que volta o estado anterior do VRR e que a outra preferência permanece.
- [ ] Selecionar manualmente VRR desligado durante a sessão. Voltar ao PC e confirmar que o app não substitui essa escolha. Confirmar que `vrr_backup.json` é removido após a restauração.

## HDR e identidade da tela após uma queda

- [ ] Repetir com HDR originalmente ligado e desligado. Alterar pelo menu e por um perfil, interromper só o app de teste e reabrir. Conferir o estado original na mesma tela física e a remoção de `hdr_backup.json`.
- [ ] Desligar a TV antes de reabrir e deixar outro monitor com o número antigo. Conferir que o HDR dele não muda e que o aviso aparece. Reconectar a TV e usar **Restaurar setup**. Repetir com telas clonadas, sem forçar a alteração em um destino ambíguo.
- [ ] Alternar HDR duas vezes e mudar de launcher dentro da sessão do menu. Conferir que sair não inverte o estado original. Fora da sessão, uma alteração feita no menu de prévia deve permanecer após uma nova sessão.

## Pedidos simultâneos na sessão

- [ ] Acionar a volta ao PC pelo controle e logo em seguida **Sair** na bandeja. Conferir que a restauração termina uma vez antes do encerramento, sem cortar áudio, RTSS ou o retorno das telas.
- [ ] Solicitar a volta durante uma alteração de resolução, HDR ou limite de FPS pelo menu ou perfil de jogo. Conferir que a mesa permanece restaurada após o último ciclo de detecção.
- [ ] Testar saída pela bandeja durante a confirmação da tela. Recusar e depois repetir confirmando. Não deve ficar uma sessão sem processo ou ser criada uma segunda cópia do setup.
- [ ] Trocar de launcher no menu da TV, voltar ao PC e iniciar outra sessão rapidamente. Conferir que um pedido de saída antigo não encerra a nova sessão. A atualização do app deve aguardar o fim da sessão.

## Captura do layout e ativação da TV

- [ ] Iniciar com monitor lateral girado à esquerda do principal e TV desligada. Verificar no backup o X negativo, a rotação e o tamanho zero da TV inativa. Restaurar e conferir o layout.
- [ ] Ligar a TV após abrir as configurações. Iniciar com a TV já em 4K a 120 Hz e como principal. Confirmar que o modo igual não é reaplicado. Repetir com 119 Hz e conferir a solicitação de 120 Hz.
- [ ] Interromper a detecção de um monitor ativo antes da captura. Se o Windows não informar o modo ou a tela principal, conferir o aviso e que as demais telas não foram desligadas.

## Identidade e modo das telas na volta à mesa

- [ ] Desligar a TV durante a sessão e conectar outro monitor que receba o número antigo dela. Com o ID salvo, confirmar que o outro monitor não é desligado nem recebe o modo da TV.
- [ ] Restaurar com um monitor original desconectado. Conferir que a tela de jogo permanece ativa. Reconectar e repetir a restauração. Conferir o principal, as posições, a rotação e a frequência.
- [ ] Verificar com o driver que informa 119 Hz ao pedir 120 Hz. Não deve haver reaplicação em sequência apenas pela diferença de 1 Hz. Conferir também o caso de 60 Hz no lugar de 120 Hz.
- [ ] Com duas telas no modo Duplicar que compartilham um único nome de origem, conferir que a sessão não inicia com um backup ambíguo.

## Restauração parcial e nova tentativa

- [ ] Iniciar uma sessão com TV e áudio HDMI. Desconectar um monitor original antes de voltar. Conferir o aviso, o arquivo `session.json` preservado e a ausência dos comandos de espera e troca de entrada da TV.
- [ ] Mesmo com falha de vídeo, conferir as tentativas de restaurar áudio, ícones, ponteiro, RTSS e notificações. Não mostrar mensagem de sucesso se houver pendências.
- [ ] Abrir o app três vezes sem o monitor. Só as duas primeiras aberturas tentam a restauração automática. Reconectar e escolher **Restaurar setup** na bandeja. Confirmar que um Big Picture aberto depois da falha não é fechado pela tentativa manual.
- [ ] Com uma cópia de teste pendente, conferir que `--start`, o atalho e a bandeja não substituem o backup. Na janela principal, cancelar e verificar os arquivos. Repetir com **Usar a mesa atual** e conferir o arquivo antigo na subpasta `recovery-…` e a nova confirmação de imagem.
- [ ] Restaurar e iniciar outra sessão antes dos 8 s das correções de ícones. Conferir que a sessão anterior não move os ícones na nova.

## Canal local de controle

- [ ] Em uma instância de teste, verificar que o cliente do usuário local recebe uma linha de resposta para `status`, `show`, `start` e `stop`. Confirmar a imagem na TV antes de esperar o sucesso de `start`.
- [ ] Pedir `stop` durante a troca de telas. Conferir que a resposta só indica sucesso depois do retorno e que uma restauração pendente aparece como `restorePending`.
- [ ] Verificar que o uso normal de um cliente local autorizado continua possível após desconectar um cliente ocioso e fechar a janela. Conferir a liberação do canal ao sair do app.

## Pacotes de atualização e complementos

- [ ] Com metadados simulados contendo pacotes Legacy, x64, x86 e ARM64 juntos, verificar a opção correspondente à arquitetura do processo e ao tipo instalado ou portátil.
- [ ] Usar metadados simulados sem arquivo adequado ou com endereço, versão, tamanho ou resumo incompatíveis. A atualização deve oferecer somente a página de versões do repositório. Não iniciar programas.
- [ ] Em ambiente descartável, conferir que os complementos usam apenas pacotes do repositório correto. Nenhum teste deve publicar uma nova versão.

## Download, cancelamento e versão portátil

- [ ] Em ambiente descartável, conferir que a versão portátil pode atualizar em uma pasta com espaços, acentos e os caracteres `&`, `%` e `!`. Conferir a reabertura e os dados da sessão anterior.
- [ ] Simular interrupção no download e conteúdo truncado, maior que o anunciado e com SHA-256 diferente. Verificar que não há instalação nem indicação de 100% e que apenas o arquivo incompleto é descartado.
- [ ] Em um ambiente isolado, cancelar o auxiliar de teste do instalador e conferir o retorno ao menu depois do limite de tempo. O botão deve voltar a responder.

## Samsung Tizen após troca de IP

- [ ] Acordar a TV no endereço salvo. Confirmar que a resposta válida na segunda tentativa dispensa a descoberta completa e que a entrada é lida só da tela Samsung escolhida.
- [ ] Em cenário de teste com respostas duplicadas para a mesma identidade, conferir que a resposta tardia no endereço antigo não libera a seleção HDMI. Escolher a TV manualmente e conferir a gravação conjunta do IP, MAC e identificador.
- [ ] Verificar a migração de Wi-Fi para Ethernet no mesmo aparelho, uma troca de IP por DHCP e a volta com outro aparelho no IP antigo.

## Integridade da autorização da TV

- [ ] Em um perfil de teste com cópia da autorização antiga da própria TV, confirmar a entrada HDMI. Conferir a migração para o arquivo da identidade estável, protegido para o usuário atual, sem registrar o conteúdo.
- [ ] Simular recusa da autorização e confirmar que o app pede novo pareamento, sem apagar arquivos de outros endereços. Fechar durante o salvamento e verificar que a cópia anterior não ficou truncada.
- [ ] Com uma chave Android TV de teste válida e a pasta temporariamente indisponível para gravação, confirmar que a falha não substitui a chave. Não usar chaves reais nos registros de teste.

## Samsung com rede ainda inicializando

- [ ] Com a TV em espera, verificar que uma resposta de energia atrasada mantém a espera limitada. O app não deve enviar o comando de ligar mais de uma vez durante a mesma tentativa.
- [ ] Conferir que uma recusa explícita, o cancelamento ou a falta de confirmação de energia impedem a troca de HDMI e o início do launcher.
- [ ] Com a TV já ligada, verificar que a leitura de energia é suficiente e a entrada HDMI é confirmada após o comando.

## Processos e janelas dos launchers

- [ ] Com várias janelas de Steam, Xbox e ControlFS, alternar entre a sessão e a mesa repetidamente. Verificar os identificadores de processo do Console Mode no Gerenciador de Tarefas e comparar depois de o sistema estabilizar.
- [ ] Fechar um launcher durante a identificação de sua janela principal. Conferir que o app responde e o restante das janelas continua funcional.
- [ ] Iniciar e encerrar Playnite e um app personalizado com mais de uma janela. Verificar a colocação da janela principal e a volta à mesa.

## Janelas do Steam e Playnite

- [ ] Com uma página intitulada “Big Picture” e um jogo SDL em tela cheia, abrir e fechar o Big Picture. Só a janela da Steam deve ser movida e receber o pedido de fechamento.
- [ ] Abrir o Playnite direto e pelo menu do Console Mode. Testar a troca da tela de carregamento pela janela principal e sair. Conferir o retorno ao destino correto.
- [ ] Jogar por mais de um minuto com o Playnite minimizado ou oculto. Voltar ao launcher e fechá-lo. Repetir encerrando o Playnite enquanto está oculto. Conferir que a sessão continua durante o jogo e detecta o encerramento do launcher.

## Restauração das saídas de áudio

- [ ] Com caixas de som para multimídia e fone USB como dispositivo padrão de comunicação, acordar a TV via rede e selecionar o HDMI na sessão. Voltar ao PC e conferir os dois padrões originais no Windows.
- [ ] Trocar o padrão no Windows depois de abrir as configurações e antes de iniciar a sessão. Repetir com duas saídas com nomes idênticos. Conferir os dispositivos reais após a saída normal e após interromper e reabrir o aplicativo.
- [ ] Desconectar um dos dispositivos originais antes de restaurar. Conferir que as demais saídas voltam e que a recuperação permanece pendente. Reconectar e tentar pelo ícone da bandeja.
- [ ] Com um diário da versão anterior, conferir a restauração pelo nome salvo. Sem uma saída anterior no diário, confirmar que um arquivo antigo de áudio não é usado.

## Saída HDMI indisponível e detecção automática

- [ ] Salvar a saída HDMI, desligar a TV, reabrir o aplicativo e alterar outra opção e o idioma. A saída indisponível continua selecionada sem acumular sufixos. Ligar a TV durante a sessão e conferir a troca.
- [ ] Testar “Ao conectar” acordando a TV pela rede. Repetir com a saída da TV já ativa, sem iniciar nenhum launcher no menu nativo. Aguardar pelo menos dez segundos e verificar a saída escolhida.
- [ ] Ligar um receiver após a entrada, simular uma falha temporária de troca e conferir a nova tentativa. Escolher outra saída no menu da sessão antes do HDMI aparecer e verificar que a escolha manual prevalece.
- [ ] Com “Não alterar”, confirmar que a sessão não força outra saída, inclusive quando a TV já está ligada.

## Rotação do log e diagnóstico

- [ ] Em uma cópia portátil de teste, usar um log com mais de 500 KiB e caracteres acentuados. Gerar uma nova entrada e abrir o diagnóstico. Conferir os registros mais recentes e a ausência de linhas cortadas.
- [ ] Com o log aberto em outro leitor, gerar entradas, fechar o leitor e gerar mais uma. Confirmar que os últimos registros permanecem no arquivo e que a próxima redução funciona.

## Privacidade do diagnóstico

- [ ] Em uma cópia de teste, abrir por um link do protocolo com parâmetros fictícios e conferir que o log registra apenas a ação escolhida e o estado da instalação.
- [ ] Inserir no log de teste exemplos fictícios de `AccessToken`, `client-key` e argumentos antigos. Conferir a prévia e o texto copiado. Os valores devem ficar ocultos e as versões e telas devem continuar visíveis. Não usar dados reais nem enviar o relatório.

## Contadores de GPU na sobreposição

- [ ] Em um PC com GPU integrada e dedicada, abrir um jogo na GPU dedicada e comparar o uso no modo detalhado e no Gerenciador de Tarefas. Conferir a VRAM antes, durante e depois do jogo.
- [ ] Em um driver sem dados de frequência ou temperatura, verificar se os demais contadores continuam atualizando. Alternar entre janela e tela cheia e conferir a leitura após fechar o jogo.

## Leituras conforme o estilo do contador

- [ ] Alternar entre FPS, compacto, detalhado e personalizado no mesmo jogo. Verificar os valores de CPU, GPU, temperaturas, relógios e memória disponíveis no driver.
- [ ] No personalizado, escolher apenas RAM, apenas CPU e apenas temperatura da GPU. Conferir os campos visíveis, inclusive após minimizar e restaurar o jogo.
- [ ] Comparar uso de CPU e alocações em sessões iguais, incluindo o estilo externo. Verificar que o estilo externo e o de FPS simples não coletam estatísticas de hardware.

## Alteração rápida da sobreposição

- [ ] Com o RTSS fechado, entrar em uma sessão e alternar rapidamente entre estilos pelo controle. Verificar que o último estilo permanece visível sem instâncias duplicadas.
- [ ] Alterar campos do estilo personalizado e encerrar a sessão imediatamente. Após cinco segundos, confirmar que o contador não reaparece e que o MSI Afterburner pode voltar a exibir os próprios dados.
- [ ] Iniciar nova sessão com o estilo externo, escolher o detalhado e voltar ao externo. Confirmar que os contadores do Console Mode param de atualizar sem alterar as preferências do RTSS.

## Atalhos compartilhando a leitura dos controles

- [ ] Configurar Home, Menu, Voltar ao PC e Visão de tarefas com combinações diferentes. Testar Xbox e DualSense por USB e Bluetooth, dentro e fora da sessão. Conferir os tempos de pressão e que cada gesto dispara uma vez.
- [ ] Segurar parte do atalho em cada controle. Repetir trocando de um controle para o outro antes de concluir a pressão longa. O atalho só deve disparar depois do tempo completo no mesmo dispositivo.
- [ ] Editar e limpar os atalhos enquanto um botão está pressionado. Conferir que é preciso soltar e apertar de novo. Testar o botão central de outro fabricante com o atalho Home configurado.
- [ ] Encerrar pelo menu da sessão e pela bandeja. Reabrir e confirmar o funcionamento da bandeja, dos atalhos, do teste dos controles e dos links do protocolo.

## Reconexão e identificação dos dispositivos HID

- [ ] Conectar um DualSense e um controle de outro fabricante, abrir o teste dos controles e verificar atalhos, indicadores dos botões e bateria. Desconectar um enquanto o outro continua acionando os atalhos.
- [ ] Alternar rapidamente entre captura, teste, sessão e bandeja. Reconectar o mesmo controle por USB e por Bluetooth e verificar que os botões voltam sem reiniciar e não ficam presos.
- [ ] Conectar mouse, teclado ou fone de ouvido Sony. Confirmar que esses dispositivos não aparecem como controles e que a entrada em outros aplicativos continua funcionando.

## Relatórios HID do botão central

- [ ] Em um controle de outra marca com botão central padrão, manter o teste aberto, pressionar e soltar vários botões e repetir com apenas um. Comparar a lista com os botões reais e conferir que uma leitura curta não deixa botões presos.
- [ ] Fechar o teste, reconectar o controle e usar o atalho Home na bandeja. Verificar que o atalho continua disponível sem deixar a tela de teste aberta.

## Atividade em segundo plano e bateria

- [ ] Iniciar na bandeja sem sessão e abrir a janela após um minuto. Confirmar que o nível atual da bateria e os símbolos do controle aparecem. Ocultar a janela com o teste de controle aberto, voltar e verificar a retomada das leituras.
- [ ] Jogar com a janela escondida e um controle com pouca carga. Conferir o aviso de bateria fraca, inclusive após reconectar um segundo controle.
- [ ] Abrir o menu da sessão com e sem jogo, trocar de Xbox para DualSense e verificar os símbolos e o nome do controle. Fechar o menu e confirmar que os atalhos globais permanecem ativos.

## Relógios e tour em segundo plano

- [ ] Iniciar o tour, alternar para outra janela por mais de uma etapa e voltar. Conferir a mesma etapa, a barra reiniciada e a navegação pelo controle.
- [ ] Ocultar a janela na bandeja e reabrir após a virada do minuto. Verificar a hora atual e a seleção anterior. Repetir após suspender o PC.
- [ ] Iniciar uma sessão no meio do minuto. No menu, verificar a virada do relógio e a do tempo decorrido em instantes distintos. Trocar o idioma e conferir o texto sem reabrir o menu.
- [ ] Fechar e reabrir o menu várias vezes. Na prévia fora de uma sessão, conferir apenas a hora e verificar no depurador que não há temporizadores duplicados.

## Foco do controle entre painéis

- [ ] No assistente de configuração, usar o direcional e A para abrir uma lista, B para fechar a lista e B novamente para voltar uma etapa. Durante a busca, B cancela. Verificar que LB, RB, Y e Menu não alteram a página por trás.
- [ ] Em um perfil de teste com restauração pendente, abrir a escolha de recuperação e alternar de janela. Ao retornar, conferir que A atua somente no diálogo e B cancela sem descartar a cópia.
- [ ] Abrir seletor, função da tela, atalhos, tour e teste do controle. Alternar de janela e voltar com mouse e controle. Verificar que o foco está no painel visível mesmo após um aviso de atualização. B deve fechar apenas o painel em primeiro plano.
- [ ] No menu durante o jogo, abrir o seletor de áudio e pressionar X/Quadrado e Delete. Nenhuma janela deve fechar ou perder som. Alternar de janela durante a confirmação de fechamento e conferir a seleção de Cancelar quando não houver foco.
- [ ] Fechar o menu e apertar A durante a animação de saída. Verificar que o item anterior não é acionado e que o menu continua utilizável ao reabrir.

## Cópia anterior à ativação do HDMI

- [ ] Começar com a TV ausente da lista do Windows e a mesa em uso. Registrar primário, posições, saídas de áudio e ícones. Iniciar a sessão e verificar que a cópia e o diário já existem durante o pareamento.
- [ ] Recusar o pareamento em uma TV de teste após a conexão HDMI. Conferir que a mesa volta ao estado original, nenhuma tela errada é desativada e o Big Picture já aberto permanece como estava.
- [ ] Interromper uma sessão de teste durante a espera pela TV. Reabrir o app e verificar a restauração da mesa, inclusive se o Windows tiver trocado a numeração. Repetir com a TV inicialmente ativa e confirmar que continua ativa.
- [ ] Se a TV passar a aparecer com identidade ambígua, conferir que a restauração fica pendente e nenhuma das duas saídas é desconectada por engano.

## Ativação da tela de jogo

- [ ] Medir do início até o launcher com uma única tela principal ativa e modo atual. Conferir que a sessão não muda o primário e continua pedindo confirmação de uma configuração nova.
- [ ] Manter um terceiro monitor desconectado no Windows e ligar a TV com atraso. Verificar que o terceiro monitor continua desativado e o primário correto é confirmado antes de ocultar a mesa.
- [ ] Com a TV indisponível ou em modo duplicado, verificar que a sessão não seleciona um monitor diferente. Repetir após a troca dos números das telas e ao abrir um launcher pelo menu nativo.

## Resolução, taxa e confirmação após HDR

- [ ] Em uma TV e porta compatíveis, selecionar 3840 × 2160 a 120 Hz com HDR ligado e desligado. Conferir a taxa nas configurações avançadas do Windows (119 ou 120 Hz) antes e depois do launcher. Testar VRR separadamente com um jogo compatível.
- [ ] Com o modo de 120 Hz salvo e uma configuração de teste limitada a 60 Hz, iniciar. Verificar a mensagem no idioma escolhido, o retorno da mesa e a ausência de nova confirmação gravada. Repetir com o modo atual.
- [ ] Trocar a numeração durante uma mudança de modo em bancada. Confirmar que nenhum pedido é enviado ao monitor substituto e que a recuperação continua disponível.
- [ ] No menu fora de uma sessão, mudar a resolução de um monitor secundário. Confirmar que o primário e as posições foram mantidos. Voltar manualmente à resolução inicial.
- [ ] Durante a sessão, escolher outro modo e encerrar. Conferir que o modo original persiste após novo login e que o monitor secundário não mudou de função.

## Volume do menu e troca de saída

- [ ] Silenciar a saída no Windows, abrir o menu do jogo e verificar a indicação de mudo. Pressionar X/Quadrado na linha de volume uma vez para voltar a ouvir no mesmo nível.
- [ ] Com volume baixo, ajustar rapidamente pelo direcional e acionar mudo no final. Fechar e reabrir o menu. Verificar no Windows que o nível final e o mudo coincidem com o menu.
- [ ] Usar duas saídas com nomes iguais ou desconectar o HDMI durante o ajuste. Verificar que o outro dispositivo não herda um volume pendente. Se a leitura falhar, o nível desconhecido não deve virar 5% ao tocar no controle.
- [ ] Repetir fora da sessão, mudar a saída padrão no Windows e reabrir o menu. Conferir que a nova saída e o mudo reais aparecem.

## Restauração dos ajustes de um jogo

- [ ] Preparar um perfil só de FPS, mudar o áudio manualmente e fechar o jogo sem encerrar a sessão. Conferir que o áudio se mantém e o RTSS recupera o limite e o estado do limitador anteriores. Repetir com e sem limite próprio da sessão.
- [ ] Usar saídas distintas para comunicação e reprodução e um perfil que escolhe outra saída. Conferir as três funções ao terminar o jogo.
- [ ] Salvar o perfil em tela sem HDR e conferir que não foi gravada uma preferência para desligá-lo. Se a TV desaparecer, verificar que o perfil não afeta o monitor que recebeu o número antigo.
- [ ] Substituir ou excluir o perfil durante o jogo. Ao sair, conferir que os ajustes anteriores à primeira aplicação ainda são restaurados, inclusive numa troca direta de jogos.

## Identidade e ícones no seletor de janelas

- [ ] Com duas janelas de teste abertas, pedir para fechar uma delas. Fechá-la por fora e abrir outra antes de confirmar. Nenhuma janela nova deve receber o pedido antigo.
- [ ] Mudar o documento ou a aba ativa enquanto o pedido de fechamento está aberto. A confirmação anterior é cancelada quando o título muda. Confirmar novamente com o título atualizado e conferir que uma pergunta para salvar mantém o cartão.
- [ ] Abrir e fechar rapidamente o menu com várias janelas de teste enquanto os ícones carregam. Verificar que não aparecem cartões antigos, o foco continua utilizável e as imagens podem ser liberadas após fechar o menu.
- [ ] Conferir que a troca e o fechamento não gravam o título no log e que o diagnóstico oculta títulos de registros antigos.

## Listas do menu e troca de dispositivos

- [ ] Abra a lista de modos numa TV com muitas resoluções. Pressione B ou Esc ainda durante a leitura. A janela deve fechar sem reabrir o seletor. Abra de novo e confira a opção atual e o foco do controle.
- [ ] Enquanto o menu estiver ocupado, confirme que A, X, Delete e setas não atuam nas janelas ou no volume por baixo. Com a lista vazia deve aparecer um aviso, sem ficar preso no seletor.
- [ ] Abra a lista de saídas, retire o fone USB e conecte outro do mesmo modelo. Selecionar a opção antiga deve gerar um aviso sem alterar a saída. Reabra a lista para ver as saídas atuais.
- [ ] Com o menu fora da sessão, inicie o modo console pela bandeja. O menu antigo deve fechar. Repita restaurando o PC enquanto o menu da sessão estiver aberto.
- [ ] Mude a numeração das telas entre a abertura do menu e a escolha de HDR ou resolução. Só a tela escolhida pode mudar. Confira o aviso se ela tiver sido desligada. Em modo duplicado, não altere um alvo ambíguo.
- [ ] Feche uma janela por outro meio antes de ativar o cartão dela. Confira o aviso na lista atualizada. Alterne itens do contador de FPS e confira se o foco continua na mesma linha.

## Perfil do jogo com o menu aberto

- [ ] Abra o perfil de A, encerre A ou inicie B sem fechar o menu. A lista antiga deve fechar, avisar e exibir o jogo atual. Tente confirmar rapidamente durante a troca e verifique que nenhum ajuste de B foi gravado em A.
- [ ] Abra o menu antes de iniciar um jogo. Confira o aparecimento e o desaparecimento da linha do perfil e a atualização de volume e saída quando o jogo troca o áudio.
- [ ] Em uma instalação de teste com configuração descartável, impeça a gravação do arquivo. Tente salvar e excluir perfis. Confira o aviso, a lista e o comportamento na próxima partida. Restaure o acesso e repita as duas operações.
- [ ] Feche o menu durante a leitura da tela e reabra depois. O nome da partida anterior não deve substituir o atual. Apague um perfil pelo menu da tela inicial e confira a lista após reiniciar.

## Fundo e bibliotecas da Steam

- [ ] Escolha o fundo com capas numa biblioteca grande. Confira o mosaico e troque rapidamente entre capas, imagem própria e gradiente. A seleção mais recente deve continuar visível e a navegação deve responder durante a busca.
- [ ] Em uma biblioteca de teste, deixe uma pasta de jogos indisponível e rode um jogo instalado em outra. Confira o nome na linha de perfil. Se o nome não puder ser lido, confira o identificador no idioma selecionado.
- [ ] Verifique o fundo com poucas capas, sem Steam e com imagem própria indisponível. A tela deve continuar utilizável mesmo sem nenhuma capa.

## Aplicativos personalizados e processos com nomes repetidos

- [ ] Inicie dois programas com o mesmo nome em pastas diferentes. Abra o segundo pelo Console Mode e confira que somente a janela escolhida é movida. Feche e inicie de novo durante o intervalo de oito segundos.
- [ ] Com um programa que reaproveita uma instância aberta, confira a pasta do executável e a janela que recebeu o foco. Um programa diferente com o mesmo nome não deve ser movido.
- [ ] Teste um launcher que sai logo após iniciar o jogo e outro que deixa dois processos candidatos. No segundo caso, defina explicitamente o processo do jogo e confirme a troca de tela na próxima sessão.
- [ ] Aguarde mais de 90 segundos sem abrir o jogo. Confira o retorno manual e o início tardio de um processo indicado explicitamente. Verifique que não há varredura contínua da árvore de processos.
- [ ] Volte ao menu nativo, inicie outro programa e encerre a sessão. No Gerenciador de Tarefas, confira se a contagem de identificadores se estabiliza após repetir o ciclo.

## Perfis de aplicativos personalizados e Epic Games Launcher

- [ ] Em um PC de teste, adicione o Epic Games Launcher como aplicativo personalizado. No campo Processo a acompanhar, indique o executável do jogo. Confira que o perfil só aparece quando o jogo está em execução e há um único processo acessível.
- [ ] Salve o perfil com as opções desejadas e feche o jogo deixando o launcher aberto. Confira a volta ao menu nativo ou ao PC. Repita e confira a aplicação de resolução, HDR, áudio e limite de FPS e o retorno aos valores anteriores.
- [ ] Teste sem Steam instalada. Depois, use o mesmo fluxo com uma partida identificada pela Steam. O perfil da Steam deve prevalecer sem aplicar dois perfis juntos.
- [ ] Inicie dois jogos de pastas diferentes com o mesmo nome de executável, um por vez. Salve configurações distintas e exclua só um dos perfis. Confira a identificação por pasta sem gravar caminhos ou argumentos no objeto do perfil.
- [ ] Retire o nome do processo, deixe a descoberta automática e confira que o perfil do aplicativo personalizado não é aplicado. Confira também o acesso a perfis Steam antigos.
- [ ] Reinicie o processo dentro dos oito segundos de tolerância. Durante a ausência temporária ele deve manter os ajustes e recusar um novo salvamento. Depois de voltar ao menu nativo, inicie outro aplicativo e confira a restauração do perfil anterior.

## Ícones dos iniciadores na TV

- [ ] Alterne a janela entre 1080p e 4K e entre telas com escalas de 100%, 150% e 200%. Confira ícones quadrados, retangulares, com transparência e com fundo escuro. Verifique a nitidez ao mover o foco.
- [ ] Mude rapidamente o tamanho da janela, o idioma e o caminho do Playnite. Confira que as bordas não ficam cortadas, que cada ícone aparece no bloco correto e que o símbolo padrão aparece quando não há ícone.

## Escala, avisos e área de arraste

- [ ] Em 1080p, 1440p e 4K, mova a janela entre telas com escalas diferentes. Use 100%, 125%, 150%, 200% e, se disponível, 300%. Clique na borda superior de cada aba e arraste apenas a barra de título. Verifique a primeira linha em tela cheia e depois de sair dela.
- [ ] Em janela estreita, confira as dicas de controle em polonês, alemão, francês e russo. Todas devem estar visíveis e os painéis devem continuar rolando com o controle.
- [ ] Em uma instalação de teste com aviso de atualização, mostre uma mensagem de configuração ou recuperação. Os dois avisos devem ficar legíveis e as ações de atualização devem continuar acessíveis sem iniciar uma atualização.
- [ ] Abra e feche o menu de sessão várias vezes e altere a escala depois. Verifique que o número de atualizações de layout não aumenta a cada reabertura e que as janelas fechadas são liberadas.

## Leitura de ícones com a janela oculta

- [ ] Inicie na bandeja e confira que as leituras de imagens do Xbox, Steam, Playnite e apps personalizados só começam ao abrir a janela. A inicialização da sessão e as verificações de instalação ainda podem consultar os executáveis.
- [ ] Adicione vários blocos, inclusive dois para o mesmo aplicativo. Alterne idioma, remova um bloco e mude o tamanho da janela enquanto os ícones carregam. Confira se os blocos duplicados recebem o ícone correto e se o removido não reaparece.
- [ ] Inicie uma partida e volte ao menu. Confira se as imagens reaparecem sem perder a seleção. Repita com um programa indisponível e confirme o ícone padrão.

## Inicialização e atualização de aplicativos

- [ ] Abrir normalmente com idioma e abertura personalizados, pelo ícone da bandeja e com `--start`. Verificar a seleção de áudio, FPS, aplicativo e a ausência da abertura nos dois modos ocultos.
- [ ] Em uma cópia de teste com configuração danificada, confirmar o aviso e o uso da cópia de segurança. Conferir também a escolha de idioma na primeira execução.
- [ ] Com dois aplicativos personalizados, selecionar o segundo e atualizar. Conferir o bloco, o caminho, os argumentos e o processo acompanhado após a atualização e após mudar o idioma.
- [ ] Com o Playnite portátil, mudar a pasta e depois desconectar o disco antes de atualizar. Conferir o aviso, a detecção padrão quando disponível e o ícone correto ao reconectar.

## Nomes e disponibilidade dos aplicativos personalizados

- [ ] Adicionar dois blocos com o mesmo executável e argumentos diferentes. Conferir os dois nomes, a descrição, o título, a identificação para leitor de tela e a seleção após trocar idioma e escala.
- [ ] Com uma unidade externa desconectada, abrir o Início e navegar pelo controle. O bloco mantém o nome do arquivo e mostra o aviso no Sistema. Outros iniciadores continuam disponíveis.
- [ ] Desconectar a unidade após carregar os ícones. Tentar abrir o executável tanto pela área de trabalho quanto pelo menu nativo. Verificar o aviso e a preservação das telas. Reconectar e testar novamente. Ao atualizar, o nome e o ícone devem reaparecer.
- [ ] Trocar ou remover o bloco durante a leitura do arquivo e sair para a bandeja. Verificar que nenhum resultado atrasado altera o bloco novo.

## Links de controle na inicialização

- [ ] Com a configuração concluída, fechar o app por completo e abrir `consolemode://menu`. Conferir a prévia sem animação, alteração de telas ou início de sessão. Repetir com a bandeja aberta e durante uma sessão.
- [ ] Confirmar que o assistente inicial, um alerta de recuperação ou a ausência de telas mostra a janela principal. O menu não deve cobrir o assistente nem um diálogo de recuperação.
- [ ] Executar `--tray` e enviar `consolemode://menu` enquanto ainda carrega. Conferir que o menu abre uma única vez. Repetir com `--start` e `--stop` durante o carregamento e conferir que o último impede a troca de telas.
- [ ] Verificar a tradução do comando do menu da sessão na bandeja após trocar o idioma. Testar também `--tray`, `--start`, `consolemode://show` e os atalhos já existentes.

## Atualizar configurações e dispositivos

- [ ] Em uma cópia de teste aberta, editar `config.json` externamente e mudar uma opção na interface. Conferir o aviso, o arquivo externo intacto e a interrupção antes de ligar a TV se tentar iniciar uma sessão.
- [ ] Em **Sistema → Tela de jogo → Atualizar configurações e dispositivos**, conferir o idioma, as telas, as saídas HDMI e a disponibilidade dos iniciadores. Verificar a navegação pelo controle e o aviso de sucesso.
- [ ] Repetir com arquivo bloqueado, maior que 8 MiB e removido. Verificar que não há substituição por padrões. Desbloquear ou corrigir o arquivo, atualizar e salvar novamente.
- [ ] Testar durante recuperação, alteração de telas, busca de TVs e sessão ativa. Atualizar deve ficar indisponível durante essas operações.

## Tela salva ausente antes de ligar a TV

- [ ] Salvar a TV e 3840 × 2160 a 120 Hz. Colocar a TV em espera até sumir do Windows. Atualizar, trocar o idioma, fechar e reabrir. Conferir a tela salva e o modo marcado como salvo. Um segundo monitor desligado não deve assumir o foco.
- [ ] Com o controle da TV ativo, iniciar a sessão e verificar o reconhecimento após o despertar mesmo com outro número no Windows. Conferir HDMI e a frequência real antes da confirmação. Ao retornar, conferir o monitor original e a desconexão da TV que estava ausente.
- [ ] Com o controle da TV desligado ou uma referência antiga apenas por número de tela, tentar iniciar. O app deve pedir para reconectar e atualizar ou escolher outra tela. Verificar também uma TV que não responde.
- [ ] Manter um terceiro monitor desconectado durante a edição. Reconectar e confirmar seu modo e função. Com monitores duplicados, verificar que nenhum comando de ocultar é enviado a uma origem ambígua.

## Cache de modos por tela

- [ ] Com duas telas de capacidades diferentes, atualizar, trocar a numeração das telas no Windows e repetir com uma delas em espera. Conferir os modos em cache de cada tela e as marcações de modos estimados e salvos.
- [ ] Iniciar com um cache antigo por número de tela. Verificar que nenhum modo da outra tela aparece como confirmado. Após ligar a TV e voltar ao PC, conferir se o cache da TV foi renovado.
- [ ] Testar telas clonadas e uma tela sem identificação. Conferir que essas leituras não apagam a lista de modos de outra tela.

## Restauração da mesa e telas extras

- [ ] Começar com um ou dois monitores ativos, uma TV e outro monitor desativado. Voltar ao PC e confirmar que o último continua desativado. Se faltar uma tela original, a TV deve continuar ligada e a cópia deve permanecer disponível.
- [ ] Comparar retorno após fechar Big Picture, Playnite ou um aplicativo próprio e após sair manualmente pelo menu. Conferir posição, rotação e taxa dos monitores, inclusive com HDR ativo e durante uma renegociação HDMI demorada.
- [ ] No monitor que precisa de uma segunda tentativa de ativação, conferir que a opção de estender todas as telas não é usada se houver uma saída que já estava desativada.

## Abertura do iniciador após confirmar a tela

- [ ] Iniciar Big Picture, Playnite e um aplicativo personalizado diretamente e pelo menu da TV. Conferir a tela, a posição da janela, HDR e o retorno depois de fechar o iniciador.
- [ ] Repetir com a mesa já desconectada, depois com uma troca rápida e uma demorada. Verificar que o iniciador só abre na tela principal confirmada, inclusive se a numeração mudar. Validar também a estratégia DDC/CI em separado.

## Modo de baixo consumo de recursos

- [ ] Abra uma configuração de uma versão anterior. Confira que **Sistema → Extras opcionais → Modo de baixo consumo de recursos** está desativado e que o contador e o fundo continuam configurados. Ative a opção com o controle, reinicie e confirme a escolha.
- [ ] Com capas da Steam e depois com uma imagem própria, inicie uma sessão direta e outra pelo menu nativo. Passe para o jogo durante a leitura das capas. Volte ao Início várias vezes e confirme que o fundo e os ícones dos blocos reaparecem sem imagens antigas.
- [ ] Com RTSS em Detalhado, confira a primeira leitura após cerca de 1 s e as demais a cada 3 s. Alterne para Somente FPS e de volta. O FPS e o tempo de quadro devem continuar acompanhando o jogo. Confira o limite e o comportamento do Afterburner.
- [ ] Compare as leituras de bateria com um controle sem fio durante o jogo (60 s) e com o menu aberto (30 s). Confira o aviso de bateria fraca, a reconexão, os atalhos e a restauração do desktop.
- [ ] Repita com a opção desativada e compare CPU, memória, tempos de quadro e retorno ao menu na mesma cena e na mesma tela. Registre a resolução e a escala. Não considere o tempo de carga das capas uma medição de FPS.

## Início automático após falha na leitura das configurações

- [ ] Use uma cópia portátil isolada com o Console Mode fechado. Guarde os arquivos e use uma TV simulada e um aplicativo de teste. Deixe uma cópia anterior de configuração v1 e um `config.json` truncado.
- [ ] Inicie com `--start`, pelo atalho do controle, pelo menu da bandeja e pela API local. Confira que o aviso aparece na janela principal sem iniciar programa, acionar a TV, aplicar ajustes ou abrir o assistente sobre o aviso. O arquivo danificado deve permanecer intacto.
- [ ] Confira tela e iniciador, inicie manualmente e confirme o modo de vídeo. Verifique a cópia `config.json.invalid-…`. Depois de encerrar a sessão, teste o início automático normal.
- [ ] Repita com arquivo bloqueado. Feche o editor e recarregue uma configuração válida em **Sistema → Tela de jogo**. Confirme que o início automático voltou a funcionar. Em uma instalação nova sem arquivo, confira que o assistente continua disponível.

## Interação durante a atualização dos ajustes

- [ ] Inicie com e sem abertura. Ao pular a animação durante uma leitura lenta, verifique o aviso de carregamento e tente trocar de aba, editar campos e iniciar o jogo com teclado, mouse e controle.
- [ ] Use **Atualizar configurações e dispositivos** e segure o botão de confirmação. A conferência deve ocorrer uma única vez. Após a leitura, confira que o foco voltou à linha se ela ainda estiver disponível.
- [ ] Confira que a janela principal pausa edições ao entrar e sair da sessão, que a pergunta de confirmação da tela continua interativa e que um erro de inicialização devolve a navegação. Repita com o assistente e o menu nativo.

## Numeração das telas durante a abertura do iniciador

- [ ] Com duas telas, atrase a abertura do iniciador e faça a TV reaparecer com outro número no Windows. Confira que a janela usa a tela escolhida, inclusive com o monitor à esquerda ou acima da tela principal.
- [ ] Teste Big Picture, Playnite e um aplicativo personalizado. Se a TV ficar ausente, clonada ou com o modo em transição, confira que o programa não desloca a janela nem o ponteiro para o monitor que herdou o número antigo. Feche o iniciador e verifique a restauração.
- [ ] Ative o estacionamento do ponteiro, use escalas de 100% a 200% e altere resolução e orientação. Confira a posição no canto da TV e o retorno do ponteiro após a sessão.

## Abrir o menu com mudança de tela

- [ ] Com a TV ligada, confirme que o menu usa a tela selecionada mesmo após uma troca de número. Teste o atalho, a bandeja, o tour e a inicialização a frio por `consolemode://menu`.
- [ ] Desligue a TV deixando outro monitor ativo. Fora de uma sessão, confirme que o menu permite ajustar a tela principal. Durante uma sessão, confirme que o menu mantém a saída para o PC, mas bloqueia os ajustes de resolução e HDR de outra tela.
- [ ] Reconecte a TV e reabra o menu. Verifique a resolução, o HDR, o som e o foco do controle, inclusive depois de fechar com B durante uma leitura lenta. Pressione o atalho duas vezes ou abra a Visão de Tarefas durante a consulta e confira que o menu não aparece atrasado.

## 0. Atalhos do controle configuráveis e primeira configuração

### Primeira abertura e atualização

- [ ] Em uma pasta de dados de teste nova, confirmar **Create + △** ou **View/Select + Y** no cartão do menu. Fora da sessão, o atalho deve estar inativo. Verificar a Visão de Tarefas em **Create + □** e a volta ao PC sem combinação atribuída.
- [ ] Atualizar uma instalação com menu sem atalho. Abrir primeiro com `--tray` e verificar que a pergunta só aparece na primeira abertura interativa. Aceitar, reiniciar e conferir o cartão, a configuração salva e a duração de 1 s.
- [ ] Repetir recusando a oferta. Reiniciar e verificar que a oferta não se repete. Remover o atalho no editor, reiniciar e confirmar que continua removido.
- [ ] Atualizar com combinações personalizadas e a preferência de uso fora da sessão. Confirmar que continuam iguais. Ocupar **Create + △** com outra ação e conferir que o conflito permite escolher outra combinação sem substituir nenhuma.

### Escolher um botão

- [ ] "Definir": mostra "Segure os botões e depois solte…" e, ao segurar, os nomes dos botões aparecem ao vivo. Ao soltar, o atalho é gravado. Resultado: ______
- [ ] O botão A que clicou em "Definir" (navegação por controle) **não** é gravado como atalho e a tela não navega enquanto captura. Resultado: ______
- [ ] Um botão sozinho (A, B, X, Y, Start, Select) é recusado com a explicação; só o botão Home pode ficar sozinho. Resultado: ______
- [ ] O direcional e o analógico não entram na captura. Resultado: ______
- [ ] Repetir a mesma combinação em outra ação é recusado ("… já é o atalho de …"); uma combinação que **contém** a outra (Select + Start + Y vs Select + Start) também. Resultado: ______
- [ ] Trocar o atalho de uma ação para a combinação que ela já tinha é aceito. Resultado: ______
- [ ] "Remover" deixa a ação sem atalho: ela não dispara mais. Resultado: ______
- [ ] Controle **PlayStation**: os nomes aparecem como Create/Options/△✕○□ e o atalho gravado funciona na sessão (o app lê o controle por HID). Resultado: ______
- [ ] Enquanto captura, um atalho já existente **não** dispara (ex.: capturar o Home com o Home já definido não abre o modo console). Resultado: ______
- [ ] Os atalhos ficam salvos ao fechar e abrir o app (`homeShortcut`, `menuShortcut`, `exitShortcut` no `config.json`). Resultado: ______
- [ ] Ajustes → cards de Home, menu da sessão e voltar ao PC mostram o mesmo estado; o "Toque curto" só fica ativo com o atalho Home definido. Resultado: ______
- [ ] Em Sistema → Controle, pressionar A na linha do menu abre o editor. A combinação só muda após a captura ou a remoção. Conferir a dica da volta ao PC quando houver um atalho atribuído.
- [ ] O toast "Menu do Console Mode" no início da sessão mostra o atalho escolhido e **não** aparece se o menu não tiver atalho. Resultado: ______
- [ ] Com um perfil antigo sem combinação do menu, recusar a oferta e verificar que nenhuma atribuição do usuário foi trocada.

## 0b. Interface Console: abas, fundo e sons

Pré-condições: interface Console ativa (Ajustes → Interface → Console, ou controle conectado no modo Automático); controle Xbox e, se tiver, PlayStation.

### Abas (LB / RB)

- [ ] Três abas no topo: Início, Sessão e Sistema. A ativa fica destacada e sublinhada; as outras, mais apagadas. Resultado: ______
- [ ] **RB** vai para a próxima aba e **LB** para a anterior; nas pontas não dá a volta. Com **L1/R1** no PlayStation (aparece L1/R1 nas dicas). Resultado: ______
- [ ] PageUp/PageDown no teclado e o clique do mouse nas abas também trocam. Resultado: ______
- [ ] A página nova entra deslizando e aparecendo: RB entra pela direita e LB pela esquerda, em cerca de 0,25 s; trocar rápido várias vezes não trava nem deixa a página pela metade. Com as animações do Windows desligadas (Acessibilidade → Efeitos visuais), a troca é instantânea. Resultado: ______
- [ ] Ao trocar de aba o foco vai para o primeiro item dela (Jogar agora, a primeira tela, a primeira linha). Resultado: ______
- [ ] LB/RB não trocam a aba com um painel aberto por cima (papel da tela, seletor, teste do controle) nem durante a sessão. Resultado: ______
- [ ] **B** em Sessão ou Sistema volta para Início; **Y** vai para Sistema e volta. Resultado: ______
- [ ] **Início** mostra o banner com "Jogar agora" e, abaixo, "Setup atual" com quatro atalhos (tela de jogo, áudio, iniciador e HDR/VRR): os três primeiros abrem a escolha e o quarto leva à aba Sessão. O texto do banner cabe em até 2 linhas, também na janela pequena. Resultado: ______
- [ ] O fundo de capas cobre a janela toda, sem faixa sem gradiente no topo (sob a barra de título). Resultado: ______
- [ ] **Sessão** mostra as telas (papéis) e os ajustes rápidos; **Sistema** tem todas as linhas de ajustes (atalhos, sons, interface, fundo, atualizações). Resultado: ______
- [ ] Janela pequena (960×760): nada some; Sessão rola e Sistema também. Resultado: ______

### Navegação pelo controle (direcional e analógico)

- [ ] Em Sessão, com o foco num ajuste rápido à direita (ex.: "Limite de FPS"), **cima** sobe para uma tela (a mais próxima), não fica parado. Resultado: ______
- [ ] Em Sessão, **baixo** das telas vai para o ajuste rápido mais próximo; esquerda/direita andam só dentro da própria fileira e param nas pontas. Resultado: ______
- [ ] Ao trocar de aba com LB/RB o foco cai no primeiro item (Início: Jogar agora; Sessão: primeira tela; Sistema: primeira linha), com o anel branco visível. Resultado: ______
- [ ] Em Início, baixo de Jogar agora vai para "Setup atual"; cima volta; cima de Jogar agora vai ao botão Modo desktop do topo. Resultado: ______
- [ ] Em Sistema, cima/baixo percorrem todas as linhas, a lista rola e o anel nunca some; nenhuma tecla "não faz nada" no meio da lista. Resultado: ______
- [ ] Segurar cima/baixo repete sem pular nem travar; uma diagonal do analógico anda na vertical. Resultado: ______
- [ ] O log (`consolemode.log`) não mostra `Controles: navegação: Parâmetro incorreto`. Resultado: ______

### Blocos e foco

- [ ] Cada tela é desenhada como um monitor: verde com ▶ para "Jogar aqui", escuro com ⏻ para "Desligar", azul para "Manter ligada"; a pílula do papel e a resolução aparecem. Trocar o papel atualiza o desenho. Resultado: ______
- [ ] O bloco em foco cresce um pouco e ganha contorno branco; volta ao normal ao sair. As linhas de Ajustes não crescem. Resultado: ______

### Plano de fundo

- [ ] Padrão ("Aurora"): fundo azul-escuro com brilhos suaves verde (alto, à direita), azul (embaixo, à direita) e roxo (no alto), e três linhas finas em arco à direita; o lado esquerdo fica escuro e o texto continua legível. Sem faixas nem serrilhado nos degradês, na TV e no monitor. Resultado: ______
- [ ] Um `config.json` com `consoleBackground: "auto"` (o padrão das versões anteriores) abre com a Aurora; quem quiser as capas escolhe "Capas da Steam". Resultado: ______
- [ ] "Capas da Steam": colagem de capas dos jogos instalados sob o gradiente, o texto continua legível; sem Steam ou sem capas, só o gradiente. Resultado: ______
- [ ] Sistema → Plano de fundo alterna Aurora / Capas da Steam / Só gradiente / Minha imagem; "Minha imagem" abre o seletor de arquivo e usa a imagem escolhida; cancelar sem imagem volta ao modo anterior. Resultado: ______
- [ ] Na aba Sistema o fundo (Aurora, capas ou imagem) escurece com transição, e as linhas de opções ficam legíveis por cima de qualquer capa; ao voltar para Início ou Sessão, o fundo clareia de novo. Resultado: ______
- [ ] Aba Sistema numa TV larga (1920 px ou mais) e na janela pequena: a lista de opções começa logo ao lado das categorias, nenhuma linha passa da borda direita e o valor (em verde) fica todo visível; textos longos (alemão, russo) quebram em até duas linhas. A linha "Limpar" fica alinhada com as outras. Resultado: ______
- [ ] Aba Sistema com o mouse: clicar em cada categoria (de Tela de jogo a Outros apps) mostra as opções dela, também depois de entrar nas opções de outra categoria pelo controle; o clique só escolhe a categoria, sem pular para a primeira opção. Pelo controle, A numa categoria entra nas opções e ← volta para a categoria delas. Resultado: ______
- [ ] A escolha fica salva ao reabrir (`consoleBackground` e `consoleBackgroundImage` no `config.json`). Resultado: ______

### Sons

- [ ] Há um som ao mover o foco, outro ao confirmar (A ou clique) e outro ao voltar (B). Resultado: ______
- [ ] Trocar de aba com LB / RB (ou Page Up / Page Down) toca um som próprio, diferente do de mover. Resultado: ______
- [ ] Clicar com o mouse (numa aba, num bloco, num botão, numa linha de Sistema ou no menu da sessão) não faz som nenhum; o mesmo botão apertado pelo controle faz. Resultado: ______
- [ ] Os sons novos (vidro ao mover, confirmação, "minimizar" ao voltar e o cursor do Selene na aba) saem no mesmo volume, sem estalo no começo ou no fim. Resultado: ______
- [ ] Sistema/Ajustes → "Sons da interface" desligado: silêncio total. Resultado: ______
- [ ] Segurar o direcional não acumula sons (um novo interrompe o anterior). Resultado: ______

- [ ] **Segurar o botão Xbox por 1 s** entra no modo console (mesmo caminho do atalho "1 Click"). Resultado: ______
- [ ] Ao configurar um atalho, deixe um controle segurando um botão e use outro para montar o atalho; a captura aceita o segundo sem esperar o primeiro soltar. Resultado: ______
- [ ] Com dois controles conectados, pressione partes diferentes do atalho em cada um, inclusive soltando um antes de pressionar o outro; a captura não combina os controles e só aceita a combinação feita em um único controle. Resultado: ______
- [ ] Durante a captura, desconecte o controle depois de pressionar parte da combinação e continue no segundo controle; o primeiro encerra sua captura e os botões do segundo não são acrescentados a ela. Resultado: ______
## 1. Atalho Home do controle (PR #27)

Pré-condições: atalho de "Abrir o Console Mode" definido (o padrão sugerido é o botão Xbox, controle **Xbox** (XInput)); app na bandeja (minimizado ou aberto com `--tray`); sessão inativa.

- [ ] **Segurar o atalho por 1 s** entra no modo console (mesmo caminho do atalho "1 Click"). Resultado: ______
- [ ] **Toque curto** no botão Xbox não faz nada no app (só a Game Bar abre, se o atalho dela estiver ligado). Resultado: ______
- [ ] Com a sessão **ativa** (Big Picture aberto), segurar o atalho de abrir **não** reinicia nada. Resultado: ______
- [ ] **Segurar o atalho de voltar ao PC por 1 s** durante a sessão restaura a mesa (igual a "Restaurar agora"). Resultado: ______
- [ ] Remover o atalho de abrir em Ajustes: ele para de funcionar, e o de voltar ao PC continua. Resultado: ______
- [ ] O log (`consolemode.log`) mostra `Controle: atalho Home` / `Controle: atalho Voltar ao PC` / `Controle: atalho Menu da sessão` a cada disparo. Resultado: ______
- [ ] Controle **PlayStation**: o botão PS como atalho de abrir na bandeja só funciona com a leitura HID ativa; confirmar o comportamento e que o app não registra erro. Resultado: ______

### Toque curto (desliga o atalho da Game Bar)

- [ ] Ligar "Toque curto no botão Xbox": `HKCU\Software\Microsoft\GameBar\UseNexusForGameBarEnabled` vira `0`; um toque curto entra no modo console. Resultado: ______
- [ ] Desligar o toque curto: a chave volta para `1` e a Game Bar volta a abrir no toque. Resultado: ______
- [ ] Com a **Steam aberta** e o toque curto ligado, o card mostra a dica sobre "Botão Guide foca a Steam". Com a Steam fechada, mostra a descrição normal. Resultado: ______
- [ ] Com a Steam aberta e a opção da Steam ligada: o toque curto abre a Steam em vez do app (esperado; a dica cobre isso). Resultado: ______

## 1b. Entrar ao conectar um controle (issue #29)

Pré-condições: Ajustes → "Entrar ao conectar um controle" **ligado**; app na bandeja (janela oculta); sessão inativa; passaram 15 s desde que o app abriu.

- [ ] Ligar um controle sem fio (ou conectar por USB): a sessão inicia sozinha. Resultado: ______
- [ ] Com a **janela aberta**, conectar o controle **não** inicia nada. Resultado: ______
- [ ] Conectar nos **primeiros 15 s** após abrir o app: nada acontece (controles já pareados se anunciam nesse momento). Resultado: ______
- [ ] Restaurar a mesa e, em menos de 30 s, o controle reconectar sozinho: nada acontece. Após 30 s, conectar de novo inicia. Resultado: ______
- [ ] Durante a sessão, um controle reconectando não reinicia nada. Resultado: ______
- [ ] O log mostra `Controle conectado: <nome>; auto-start sim/não` a cada conexão. Resultado: ______
- [ ] Com a opção **desligada** (padrão), nada disso acontece. Resultado: ______

## 1b2. Acordar o PC pelo controle (issue #155)

Usar Windows 11 com o controle ligado por USB e repetir com DualSense por Bluetooth em adaptador USB. Fazer leituras antes de qualquer alteração. Usar uma máquina de teste autorizada para o UAC e a suspensão.

- [ ] Executar `powercfg /a`, `powercfg /devicequery wake_programmable` e `powercfg /devicequery wake_armed`. Anotar S3 ou S0 de baixo consumo (Modern Standby). Distinguir dispositivos configuráveis dos já armados. Tratar nomes iguais ou traduzidos pelo ID de instância.
- [ ] Comparar `Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceWakeEnable | Select-Object InstanceName,Enable` com `Get-PnpDevice -PresentOnly | Where-Object { $_.Class -in 'Bluetooth','HIDClass','USB','XboxComposite','XnaComposite' } | Select-Object Class,FriendlyName,InstanceId,Status`. Conferir a cadeia de pais até o rádio e as contagens do log. Repetir com dois rádios, nomes em inglês e polonês, dispositivo sem classe e rádio sem entrada WMI.
- [ ] Abrir o aplicativo, o tour e a bandeja sem entrar nos ajustes do controle. Não deve surgir PowerShell para essa consulta. Abrir **Sistema → Controle** e conferir a leitura assíncrona. Reconectar e retomar da suspensão. Conferir que o resultado é atualizado ao voltar aos ajustes.
- [ ] Simular no ambiente de teste falta de acesso, tempo esgotado, saída vazia, JSON inválido, lista vazia, falha de associação e descarte pelo filtro. Conferir o motivo no log sem endereço do dispositivo nem saída bruta. Mostrar nova tentativa quando faltam dados.
- [ ] Confirmar que controle pareado, teclado, mouse, dispositivo de áudio Sony e hub USB não são confundidos com o rádio. Com o rádio identificado e sem entrada para ativação no Windows, conferir o aviso sobre USB ou driver. Com o controle no cabo, verificar a mensagem para a conexão correta.
- [ ] Um dispositivo já armado dispensa UAC. Com dois alvos disponíveis, escolher só um e cancelar o UAC. Conferir que nada mudou. Repetir desconectando o escolhido durante o UAC. Verificar o aviso e a lista atualizada.
- [ ] Autorizar somente o alvo escolhido. Comparar novamente os IDs e o estado de cada dispositivo. Conferir que só o escolhido mudou. Uma nova leitura deve confirmar a ativação. Restaurar manualmente a condição inicial do equipamento de teste após a prova.
- [ ] Suspender pelo Windows, pressionar PS ou Xbox e executar `powercfg /lastwake` logo após o retorno. Registrar a origem quando disponível. Se não houver origem, marcar o resultado como inconclusivo. Repetir por cabo e por Bluetooth. Distinguir suspensão de hibernação, PC desligado e Wake-on-LAN da TV.
- [ ] Com **Entrar ao conectar um controle** ativo e o aplicativo na bandeja, conferir separadamente o comportamento ao reconectar após o retorno.
## 1b3. Perfis por jogo (issue #69)

Pré-condições: dois jogos da Steam instalados (de preferência um que aceite outra resolução sem reiniciar); RTSS instalado para o limite de FPS; sessão ativa.

- [ ] Sem jogo rodando, o menu da sessão **não** mostra a linha "Perfil do jogo". Com um jogo aberto (pelo Big Picture), em até ~5 s a linha aparece com "<jogo>: sem perfil". Resultado: ______
- [ ] No menu, trocar resolução, HDR, FPS e saída de áudio; depois **Perfil do jogo → Salvar os ajustes atuais**: a linha passa a "<jogo>: perfil salvo" e Ajustes → **Perfis por jogo** lista o jogo com o resumo certo. Resultado: ______
- [ ] Fechar o jogo: a resolução, o HDR, o FPS e o áudio voltam ao que eram quando o jogo abriu. O log mostra `Perfil por jogo: … fechou; voltando a tela de antes`. Resultado: ______
- [ ] Abrir o mesmo jogo de novo: o perfil é aplicado sozinho (log `aplicando o perfil de …`) e desfeito ao fechar. Resultado: ______
- [ ] Abrir **outro** jogo sem perfil: nada muda. Trocar direto de um jogo com perfil para outro: o primeiro é desfeito antes. Resultado: ______
- [ ] Jogo aberto pelo **Playnite** ou pelo **app Xbox** (jogo da Steam): o perfil também vale. Resultado: ______
- [ ] **Voltar ao PC** com o jogo ainda aberto e perfil aplicado: a mesa volta exatamente como antes da sessão (resolução, HDR, FPS, áudio). Resultado: ______
- [ ] A saída de áudio do perfil desconectada (fone desligado): o resto do perfil é aplicado e o log diz que a saída não está ativa. Resultado: ______
- [ ] Apagar: pelo menu da sessão (Perfil do jogo → Apagar), em Ajustes (botão **Apagar**) e na aba Sistema → Ao entrar no modo console → Perfis por jogo. Sem perfis, a linha da aba Sistema fica desativada. Resultado: ______

## 1c. Menu da sessão e painel rápido

### Menu completo, prévia e janelas

- [ ] Abrir o menu completo pela bandeja ou expandir o painel com **LB / RB**, **L1 / R1** ou **F2**. Verificar a lateral de opções e a grade de janelas na tela de jogo.
- [ ] Fora de uma sessão, habilitar o atalho explicitamente e testar a prévia. Desabilitar o atalho e confirmar que a bandeja e `consolemode://menu` continuam disponíveis.
- [ ] Na prévia: o FPS não aparece, "Voltar ao PC" vira "Fechar menu" e só fecha o menu, e "Sair do Console Mode" fecha o app sem restaurar nada. Volume, saída de áudio, resolução e HDR valem de verdade (não há sessão para desfazê-los). Resultado: ______
- [ ] O painel lateral entra deslizando pela esquerda com as linhas em cascata, as janelas sobem e aparecem, e ao fechar (B, Esc ou o atalho) tudo some em ~0,2 s. Com as animações do Windows desligadas, abre e fecha sem movimento. Resultado: ______
- [ ] A linha/card em foco ganha contorno branco e cresce um pouco; há som ao mover, confirmar e voltar. Resultado: ______
- [ ] Direcional entre o painel lateral e o grid de janelas (esquerda/direita) e dentro de cada um (cima/baixo) nunca fica "morto"; com o seletor (resolução, áudio, FPS) aberto o foco não escapa para trás. Resultado: ______
- [ ] **Janelas**: lista as janelas abertas (ícone, programa e título) em ordem de frente para trás. A traz a escolhida para a frente (restaura se estiver minimizada) e fecha o menu; X (□ no PlayStation) ou Delete pede para a janela fechar e o card some quando ela fecha; uma que pergunta "salvar?" mantém o card. Resultado: ______
- [ ] **Confirmação ao fechar janela**: pelo X do controle, Delete e botão de fechar no cartão, aparece um modal com o título correto; Cancelar ou B mantém a janela aberta e devolve o foco ao cartão; confirmar fecha só a janela selecionada. Enquanto o modal está aberto, direcional, A, X e B não acionam opções atrás dele. Resultado: ______
- [ ] **Cartões das janelas**: todos os cartões têm o mesmo tamanho, com título curto ou de duas linhas. Cada um mostra o ícone do próprio programa, nítido e do mesmo tamanho: um programa comum (Bloco de Notas, navegador), a Steam, uma pasta do Explorador e um app da Microsoft Store (Calculadora, Configurações). Só um programa sem ícone fica com o ícone genérico no círculo. Resultado: ______
- [ ] **Visual da confirmação**: o modal é um cartão centralizado com cantos arredondados, o ícone, o programa e o título da janela escolhida, "Cancelar" (em foco ao abrir) e "Fechar janela" em vermelho, lado a lado e da mesma largura; título longo quebra em até 2 linhas sem estourar o cartão. Resultado: ______
- [ ] **Falha ao ativar uma janela**: abra o menu com o Bloco de Notas aberto, feche o Bloco de Notas por outro meio depois de a lista carregar (por exemplo, `taskkill /IM notepad.exe /F`) e escolha o card obsoleto com A. O menu continua aberto, o foco permanece no card e o log mostra `Janelas: trocar ... => não conseguiu`; uma falha do Windows ao trazer uma janela válida para frente também deve manter o menu aberto. Resultado: ______
- [ ] A lista não mostra o próprio menu, a barra de tarefas, a área de trabalho nem apps UWP suspensos; sem janelas mostra "Nenhuma janela aberta". Resultado: ______
- [ ] Em sessão (Big Picture/Playnite aberto): trocar para outra janela **não** restaura a mesa, e voltar ao Big Picture pelo grid funciona; uma janela aberta na tela de jogo aparece na lista. Resultado: ______
- [ ] Monitor com escala de 150% ou 200% (a TV 4K): nada fica cortado nem minúsculo. Resultado: ______
- [ ] **Sem moldura**: nenhuma borda clara em volta da tela (antes havia um quadro de ~3 px do Windows); o fundo vai até as quatro bordas. Resultado: ______
- [ ] **Vidro condicional**: com Configurações → Personalização → Cores → "Efeitos de transparência" **ligado**, o jogo aparece desfocado e escurecido atrás; **desligado**, o painel fica escuro e sólido, com o mesmo contraste; trocar a configuração com o menu aberto atualiza na hora. Resultado: ______
- [ ] **Marcador de seleção**: um contorno branco de 2 px encostado na borda da linha ou do card (sem vão de fundo entre os dois e sem ser cortado na ponta da lista); as linhas do painel não mudam de tamanho e os cards de janela crescem ~4%. O modo de ajuste do volume mostra ◀ ▶ e o contorno acompanha. Resultado: ______
- [ ] **Controle**: esquerda, vinda do grid, volta à linha do painel de onde você saiu; cima/baixo param nas pontas do painel e do grid (não pulam para o outro lado nem para o card ao lado); o seletor (resolução, áudio, FPS) devolve o foco à linha que o abriu; ao fechar uma janela (X) o foco vai para o card seguinte, ou para "Voltar ao jogo" se não sobrar nenhum. Resultado: ______
- [ ] **Volume**: A liga o modo de ajuste, ◀/▶ mudam de 5 em 5, cima/baixo não fazem nada nele, X (□) muda o mudo, B (ou sair da linha) sai do ajuste sem fechar o menu. Resultado: ______
- [ ] **Legibilidade a 3 m**: rótulos (16 px), dicas (17 px) e valores (19 px) legíveis no sofá, a 1080p e a 4K com escala; em modo de alto contraste do Windows os textos e fundos usam as cores do sistema. Resultado: ______

Pré-condições: sessão ativa com Big Picture (ou jogo borderless) na tela; controle Xbox ou PlayStation; atalhos do menu e de voltar ao PC definidos. Nos passos abaixo, "Select + Y" e "Start + Select" são os atalhos sugeridos: use os que você escolheu.

- [ ] Segurar **Select + Y / Create + △** por 1 s. Verificar um único painel lateral no monitor do jogo, com foco em **Voltar ao jogo**, sem janelas, convite do tour ou botões de encerrar a sessão. Soltar em etapas e confirmar que nada foi ativado.
- [ ] Soltar, repetir o atalho e conferir o retorno à janela do jogo. Com o painel aberto, usar **○ / B / Esc** para sair da edição de volume, fechar um seletor ou voltar do menu completo ao painel. Na raiz, fechar o painel sem restaurar o PC.
- [ ] Conferir que o aviso de entrada dura cerca de 7 s e mostra a combinação atual, o tipo de controle e 1 s. Repetir com atalho removido e verificar a orientação de configuração.
- [ ] No menu completo, conferir relógio, tempo de sessão e controle. No painel compacto, verificar que o cabeçalho, os rótulos, a bateria e as dicas cabem no espaço disponível.
- [ ] Em **Volume**, confirmar com A / ✕, ajustar com ◀ / ▶, conferir o valor no Windows e testar mudo com X / □. Sair da edição e expandir o menu para as verificações a seguir.
- [ ] **Resolução:** abre a lista com a atual marcada; escolher outra aplica na TV, o Big Picture continua aberto e a sessão não se encerra sozinha. Ao restaurar no fim, a resolução original volta. Resultado: ______
- [ ] **Saída de áudio:** lista só saídas ativas; escolher troca o som na hora e o "ao conectar" não desfaz. Resultado: ______
- [ ] **Limite de FPS** (só com RTSS): trocar o limite vale no jogo; "Sem limite" desliga o limitador; ao restaurar, o RTSS volta ao que era antes da sessão. Resultado: ______
- [ ] **HDR:** alternar liga/desliga na TV; ao restaurar, o HDR volta ao estado de antes da sessão (inclusive se você desligou um que estava ligado). Resultado: ______
- [ ] Ao expandir e recolher o menu, verificar que o tamanho da janela acompanha o painel e que o foco continua em uma linha visível.
- [ ] **Voltar ao PC** restaura e o app fica na bandeja; **Sair do Console Mode** restaura e fecha o app. Resultado: ______
- [ ] Com **Start + Select / Options + Create** atribuído à volta ao PC, confirmar a restauração direta. Sem atribuição, verificar que esse gesto não encerra a sessão.
- [ ] Com **PlayStation**: D-pad/✕/○ funcionam no menu (a janela toma o primeiro plano). Resultado: ______
- [ ] Comparar o modo sem bordas com a tela cheia exclusiva. Se o painel não puder ficar acima da imagem, registrar a limitação e verificar que o atalho ainda consegue fechá-lo sem encerrar a sessão.
- [ ] Após a configuração inicial, abrir `consolemode://menu` fora da sessão e conferir a prévia na tela de jogo ativa ou na principal.

### Tour guiado do menu

Pré-condição para o convite: `SessionMenuTourDone` ausente ou `false` no `config.json` da pasta de dados.

- [ ] Abrir o menu completo pela bandeja com o tour pendente e conferir o convite. O painel compacto aberto pelo atalho deve ir direto aos controles. Testar **Y / △** e **F1** para iniciar o tour por escolha do usuário.
- [ ] **Agora não** (ou B): o cartão some, o foco volta para "Voltar ao jogo" e o convite **não** aparece mais ao reabrir o menu (`SessionMenuTourDone: true` no config). Resultado: ______
- [ ] **Fechar o menu com o convite aberto** (pelo atalho): o convite aparece de novo na próxima abertura. Resultado: ______
- [ ] **Paradas**: A avança por Voltar ao jogo → Explorador de arquivos → Volume → Tela e som → FPS (só com RTSS e fora da prévia) → Janelas → Voltar ao PC (ou "Fechar menu" na prévia) → Sair do Console Mode. Cada parada escurece o resto do menu, contorna na cor de destaque só as linhas certas (resolução e áudio juntas e o HDR à parte quando as linhas de FPS estão entre eles) e mostra "n de N". Resultado: ______
- [ ] **Balão**: fica à direita do painel lateral, na altura das linhas destacadas, sem sair da tela; na parada Janelas fica sobre o painel lateral. Os textos não ficam cortados a 1080p nem a 4K com escala. Resultado: ______
- [ ] **Rolagem**: numa tela em que o painel lateral precisa rolar (1080p com escala de 125%+), as paradas Voltar ao PC e Sair do Console Mode rolam o painel até as linhas e o destaque acompanha. Resultado: ______
- [ ] **Textos das saídas**: em sessão, "Voltar ao PC" explica que restaura e o app fica na bandeja, e "Sair do Console Mode" que também fecha o app; na prévia, "Fechar menu" diz que só fecha o menu. Resultado: ______
- [ ] **Controle no tour**: A e → avançam, ← volta uma parada (nunca para o convite), B sai; nenhum botão aciona a opção destacada nem mexe no menu por trás (X não fecha janela, Y não reinicia o tour). Na última parada o botão diz "Entendi" e encerra. Resultado: ______
- [ ] **Teclado e mouse no tour**: Enter/Espaço acionam o botão em foco no balão, Tab alterna entre os dois, ←/→ trocam de parada, Esc sai; clicar numa linha destacada não faz nada. Resultado: ______
- [ ] **Ver de novo**: Y (△) ou F1 com o menu aberto inicia o tour direto, sem convite; a barra de dicas mostra "Y Tour". Com o seletor ou a confirmação de fechar janela aberta, Y não faz nada. Resultado: ______
- [ ] **Select + Y não abre o tour**: com o atalho do menu em Select + Y, segurar o atalho para **fechar** o menu não mostra o tour antes de fechar. Resultado: ______
- [ ] **Pelas Configurações**: Ajustes → "Tour do menu da sessão" → "Ver o tour" (desktop) e Sistema → "Tour do menu da sessão" (interface Console) abrem o menu em prévia já com o tour, sem convite. Resultado: ______
- [ ] Ao sair do tour, o foco volta para a linha ou o card onde estava antes. Sem animações do Windows, o tour aparece e troca de parada sem movimento. Em alto contraste, o véu e o balão usam as cores do sistema. Resultado: ______

## 1d. Explorador de arquivos (ControlFS) no menu da sessão

Pré-condição: ControlFS instalado (https://github.com/nextestudios/ControlFS), exceto nos itens de instalação pelo menu.

- [ ] Abrir o painel e expandir o menu. Conferir o Explorador de arquivos (ControlFS) no topo da lateral esquerda, fora da lista que rola.
- [ ] Direcional para cima a partir de "Voltar ao jogo" chega nele; A abre o ControlFS em tela cheia na TV, por cima do jogo/Big Picture, e o menu fecha. Resultado: ______
- [ ] O ControlFS abre **sempre em tela cheia** na tela da sessão (a TV), cobrindo-a por inteiro, mesmo que ele estivesse em janela ou maximizado; se já estava em tela cheia, nada muda. Resultado: ______
- [ ] Se outra aplicação permanecer em primeiro plano porque o Windows negou o foco ao ControlFS, o F11 não é enviado a ela; a janela de outra aplicação não muda de estado. Resultado: ______
- [ ] Abrir de novo com o ControlFS já aberto só o traz para a frente (continua um processo só no Gerenciador de Tarefas). Resultado: ______
- [ ] O ControlFS responde ao controle logo de cara (o foco do controle fica com ele, sem o Console Mode reagir aos botões). Resultado: ______
- [ ] Com o ControlFS já aberto: A só o traz para a frente (não abre uma segunda instância). Resultado: ______
- [ ] A sessão **não** termina nem restaura a mesa enquanto o ControlFS está na frente; ao sair dele (Menu do ControlFS → Sair) volta-se ao jogo. Resultado: ______
- [ ] Select + Y com o ControlFS na frente abre o menu por cima dele (saída de emergência). Resultado: ______
- [ ] **Instalar pelo menu** (desinstale o ControlFS antes): a linha diz "Não instalado · aperte para baixar e instalar". A começa o download: a linha mostra "Baixando… N%" com a barra enchendo, depois "Instalando…" com a barra em movimento, sem nenhuma janela de instalador nem pedido de administrador. Ao terminar, o menu continua aberto na frente e a linha diz "Instalado · aperte para abrir"; o ControlFS **não** abre sozinho. O A seguinte abre o ControlFS em tela cheia na tela da sessão, já na frente. Resultado: ______
- [ ] Durante o download o menu continua respondendo (direcional, volume); apertar A de novo na linha não começa um segundo download. Resultado: ______
- [ ] Fechar o menu durante a instalação: ela termina em segundo plano e o ControlFS **não** abre por cima do jogo; ao reabrir o menu a linha já diz "Navegue pelos seus arquivos com o controle". Resultado: ______
- [ ] Sem internet (cabo/Wi-Fi desligado): A na linha mostra "Não deu para instalar · aperte para abrir a página de download" e o log registra `ControlFS: instalar: ...`; o A seguinte abre a página de releases no navegador. Reabrindo o menu, a linha volta a oferecer a instalação. Resultado: ______
- [ ] Depois de instalado pelo menu, o ControlFS aparece em Configurações → Aplicativos instalados e nenhum `ControlFS-Setup-x64.exe` sobra em `%TEMP%ConsoleModeUpdate`. Resultado: ______
- [ ] Fora da sessão (prévia do menu) o painel funciona igual. Resultado: ______

## 1e. Cursor do mouse: ocultar e controlar pelo controle

Pré-condição: um emulador ou jogo que deixa o cursor visível (ex.: um emulador aberto pelo Playnite).

### Ocultar o cursor
- [ ] Menu da sessão: a linha "Ocultar o cursor do mouse" começa em Desativado, com a explicação embaixo inteira (sem cortar). Na prévia (fora da sessão) a linha não aparece. Resultado: ______
- [ ] A na linha: Ativado, e o cursor some da TV, também por cima do emulador. Resultado: ______
- [ ] Com ele oculto, deixe parado e depois mexa o mouse físico: o cursor **não** volta sozinho. Resultado: ______
- [ ] A na linha de novo: Desativado, e o cursor volta com o esquema de ponteiros do Windows de sempre (tamanho e cor de Configurações → Acessibilidade → Ponteiro do mouse). Resultado: ______
- [ ] Com o cursor oculto, ligar "Controlar o mouse com o controle" desliga "Ocultar o cursor" (o cursor aparece); ligar "Ocultar o cursor" desliga o controle do mouse. Resultado: ______
- [ ] Voltar ao PC com o cursor oculto: ele reaparece normal na mesa, e na próxima sessão a linha começa em Desativado. Resultado: ______
- [ ] Ajustes (PC e aba Sistema da interface Console) não têm mais a opção de ocultar o cursor. Resultado: ______
- [ ] Encerre o Console Mode à força (Gerenciador de Tarefas) com o cursor oculto: o cursor continua invisível até abrir o Console Mode de novo, que o restaura logo na abertura (log: `Cursor: restaurado após um encerramento inesperado`). Resultado: ______

### Controlar o mouse pelo controle (Xbox **e** PlayStation)
- [ ] Menu da sessão: a linha "Controlar o mouse com o controle" mostra Desativado e a ajuda com o botão certo do controle (A no Xbox, ✕ no PlayStation). Na prévia (fora da sessão) a linha não aparece. Resultado: ______
- [ ] A na linha: passa a Ativado. Enquanto o menu está aberto, os analógicos e o A continuam navegando no menu, sem mexer no cursor. Resultado: ______
- [ ] Fechar o menu (B ou "Voltar ao jogo"): o A que fechou o menu **não** vira clique. Resultado: ______
- [ ] Analógico esquerdo move o cursor com o jogo em primeiro plano; inclinação leve = movimento fino, inclinação total atravessa a TV em ~1 s, igual em 1080p e 4K. Resultado: ______
- [ ] Analógico direito para cima/baixo rola a página (navegador, lista do emulador); para os lados rola na horizontal onde houver. Resultado: ______
- [ ] A uma vez = clique esquerdo (com um pequeno atraso, ~¼ s); A duas vezes rápido = clique direito (abre o menu de contexto); A segurado = arrastar (solte para largar). Resultado: ______
- [ ] Com o DualSense/DualShock **sem** Steam Input (lido por HID) o cursor também se move e clica. Resultado: ______
- [ ] Voltar ao PC e iniciar outra sessão: a opção começa Desativada de novo. Resultado: ______
- [ ] Limitação esperada: o jogo também recebe o A e os analógicos. Em programas abertos como administrador o cursor não mexe (o Windows bloqueia a entrada vinda de um app comum). Resultado: ______

## 1f. Bateria do controle (issue #70)

Onde aparece: no cabeçalho do menu da sessão (depois de "controle Xbox detectado") e na barra de cima da interface Console, ao lado do relógio. Atualiza a cada 30 s, ao conectar um controle e ao abrir o menu. Com vários controles, mostra o mais descarregado.

- [ ] Controle Xbox sem fio (Bluetooth ou adaptador): ícone de bateria + porcentagem. Se só o XInput responder, o número vem com "~" (5/30/65/100 %). Compare com Configurações → Bluetooth do Windows. Resultado: ______
- [ ] DualSense por USB: porcentagem (de 10 em 10, ex.: 65 %) com o ícone de carregando. Resultado: ______
- [ ] DualSense por Bluetooth: porcentagem sem o ícone de carregando; desconecte e reconecte e o valor volta em até ~30 s. Resultado: ______
- [ ] DualShock 4 por USB e por Bluetooth: igual ao DualSense (por Bluetooth, só depois que o controle passa a mandar o relatório completo; com a Steam aberta isso é imediato). Resultado: ______
- [ ] Controle com fio sem bateria (Xbox com fio, genérico): nenhum indicador, nem no menu nem na barra. Resultado: ______
- [ ] Carregando: ligue o cabo num controle sem fio; em até ~30 s o ícone muda para o de carregando. Resultado: ______
- [ ] Bateria fraca na sessão: com um controle em 15 % ou menos, aparece um aviso no canto da TV ("Bateria do controle fraca"), sem tirar o foco do jogo; não repete a cada 30 s. Aparece de novo só em 5 % ou menos, ou depois de carregar. Fora da sessão não há aviso. Log: `Controle: bateria fraca (...)`. Resultado: ______
- [ ] Leitor de tela (Narrador) no indicador: lê "Bateria do controle: 65%" (e ", carregando"). Resultado: ______

## 2. Links `consolemode://`

- [ ] `start consolemode://start` no `cmd` com o app **fechado**: abre e entra no modo console. Resultado: ______
- [ ] `consolemode://start` com o app **aberto**: entra no modo console sem abrir segunda instância (só um `ConsoleMode.exe` no Gerenciador de Tarefas). Resultado: ______
- [ ] `consolemode://stop` durante a sessão: restaura a mesa. Com sessão inativa: só mostra a janela. Resultado: ______
- [ ] `consolemode://show`: traz a janela para frente (da bandeja também). Resultado: ______
- [ ] Versão **instalada**: o instalador registra o protocolo; desinstalar remove `HKCU\Software\Classes\consolemode`. Resultado: ______
- [ ] Versão **portátil** movida de pasta: ao abrir, o registro passa a apontar para o novo caminho (log `Protocolo: consolemode:// registrado`). Resultado: ______

## 3. Interface Console

Pré-condições: Ajustes → Interface = **Automático** (padrão).

### Abertura e troca
- [ ] Com um controle **PlayStation** (ou Xbox por Bluetooth) já ligado antes de abrir o app: abre em Console mesmo assim (re-detecção em 1,5 s e 4 s). Resultado: ______
- [ ] Abrir o app em Desktop (sem controle) e então ligar um controle: aparece o chip "Controle detectado · aperte A para o modo console" no rodapé e, em modo Automático, a interface troca sozinha. Resultado: ______
- [ ] Em Desktop com o chip visível, apertar A ou Start no controle troca para Console. Com a janela em segundo plano, apertar A **não** troca. Resultado: ______
- [ ] Ao entrar na interface Console, o controle responde **imediatamente**, sem precisar trocar de tela. Resultado: ______
- [ ] Com um controle conectado, o app abre na interface Console, **maximizado**. Sem controle, abre na Desktop. Resultado: ______
- [ ] Aberto pelo botão Home (segurar) sem outro controle detectável: abre em Console. Resultado: ______
- [ ] Botão "Modo desktop" (canto superior direito) volta à Home atual, a janela volta ao tamanho anterior, e o `config.json` grava `"uiMode": "desktop"`. Resultado: ______
- [ ] Botão de controle no rodapé da Home desktop (ao lado do feedback) leva à interface Console e grava `"uiMode": "console"`. Resultado: ______
- [ ] Ajustes → Interface: as três opções funcionam e sobrevivem a fechar e abrir o app. Resultado: ______
- [ ] Trocar o idioma em Ajustes e voltar para Console: todos os textos, incluindo os cartões, trocam. Resultado: ______
- [ ] Em alemão, francês e russo (textos mais longos), percorrer Home, Ajustes, menu da sessão e tutorial nas duas interfaces: nenhum botão, cartão ou linha do menu corta o texto ou sobrepõe outro elemento. Resultado: ______
- [ ] Instalador em alemão, francês e russo: o diálogo de idioma lista os três, as opções de atalho e de iniciar com o Windows aparecem sem caracteres quebrados, e o app abre no idioma escolhido. Resultado: ______

### Navegação por controle (Xbox **e** PlayStation; a janela precisa estar em primeiro plano)
- [ ] **Interface Desktop:** D-pad move o foco entre tiles, o seletor de papel, os cards de Ajustes e os ComboBoxes; A abre um ComboBox, D-pad percorre, A escolhe, B fecha; Start abre e fecha Ajustes; Y vai para a interface Console; no tutorial, A avança e B pula. Resultado: ______
- [ ] Desconectar o controle no meio do uso e reconectar: a navegação volta a funcionar sem reiniciar o app (log mostra no máximo uma linha `Controles: ...`). Resultado: ______
- [ ] O primeiro toque após um clique de mouse só mostra o anel de foco; o segundo age. Resultado: ______
- [ ] Ao abrir, o foco está em **Jogar agora** (anel grosso). Resultado: ______
- [ ] D-pad e analógico esquerdo movem o foco: Jogar → cartões de ajustes → cartões de telas → "Modo desktop", e de volta. Segurar uma direção repete. Resultado: ______
- [ ] **A** num cartão de tela abre o painel "O que a tela X faz?" com foco em "Jogar aqui"; A escolhe; **B** fecha sem mudar. Resultado: ______
- [ ] **A** num cartão de ajuste rápido cicla o valor (Abrir, Áudio, Resolução, HDR, VRR, FPS) e o resumo no topo acompanha. Resultado: ______
- [ ] **Start/Options** com foco em qualquer lugar inicia a sessão; **Y/△** abre "Todos os ajustes" (interface Desktop). Resultado: ______
- [ ] As dicas do rodapé mostram A/B/☰/Y com Xbox e ✕/○/OPTIONS/△ com PlayStation. Resultado: ______
- [ ] Teclado: setas, Enter e Esc fazem o mesmo que D-pad, A e B. Resultado: ______
- [ ] Com o **Big Picture em primeiro plano** (sessão ativa), apertar A no controle **não** aciona nada na janela do app. Resultado: ______
- [ ] Voltar ao app (Alt+Tab) durante a sessão: a tela "Modo console ativo" tem foco em **Voltar ao PC**; A restaura. Resultado: ______

### Visual a 3 m da TV
- [ ] Textos e anel de foco legíveis no sofá; nenhum cartão cortado em 1080p e em 4K com escala 150 %. Resultado: ______
- [ ] Com 3+ monitores, os cartões de telas rolam horizontalmente ao mover o foco. Resultado: ______

## 3b. DualSense / HID (controle aparece mas não responde)

- [ ] Ajustes → "Testar controle" (nas duas interfaces): com o DualSense por **USB**, apertar ✕, ○, D-pad e mexer o analógico mostra os índices (Cross=1, Circle=2), o hat e os eixos na "Leitura ao vivo", e a linha "→" mostra Confirm/Back/Up… Resultado: ______
- [ ] O mesmo por **Bluetooth**. Resultado: ______
- [ ] Com o **Steam aberto** e suporte a PlayStation ligado: se a leitura fica vazia, fechar o Steam faz voltar (é o Steam Input capturando o controle). Resultado: ______
- [ ] "Copiar diagnóstico" cola dispositivos + amostra; o `consolemode.log` tem a linha `Controles: …` de abertura com o DualSense listado. Resultado: ______
- [ ] Desconectar e reconectar durante o teste: a lista atualiza e a leitura continua. Resultado: ______
- [ ] Um controle HID que manda leitura impossível (ex.: Switch Pro pelo driver genérico, com 6 ou mais botões "apertados" sozinhos) é ignorado mesmo quando também aparece em Windows.Gaming.Input: o app não navega nem inicia a sessão sozinho, e o log mostra `Controles: … ignorado: leitura inválida`. Reabrir o app tenta de novo. Resultado: ______
- [ ] Com um controle HID defeituoso e outro controle normal conectados, o defeituoso não gera ações pelo HID nem pela projeção Windows.Gaming.Input, e o controle normal continua navegando. Resultado: ______

## 3c. Mandar a Steam para a bandeja ao voltar ao PC

Pré-condições: lançador = Steam Big Picture; Ajustes → "Mandar a Steam para a bandeja ao voltar ao PC" **ligado** (padrão); nenhum jogo aberto.

- [ ] Voltar ao PC por cada caminho (botão "Voltar ao PC", menu da sessão, atalho do controle, `consolemode://stop`, tray → Restaurar): o **Big Picture fecha**, a janela principal some e a **Steam continua em execução na bandeja**. Resultado: ______
- [ ] Sair pelo próprio Big Picture (Sair → Sair do Big Picture): a mesa volta e a Steam permanece na bandeja. Resultado: ______
- [ ] O processo da Steam continua no Gerenciador de Tarefas; clicar no ícone da bandeja reabre o cliente sem login nem reinício. Resultado: ______
- [ ] Com um **jogo da Steam rodando**: a Steam fica aberta e o log mostra `Steam: mantida aberta (jogo em execução, id …)`; o Big Picture ainda é fechado. Resultado: ______
- [ ] Com um **jogo SDL em tela cheia sem bordas** aberto (ex.: CS2, Dota 2, Half-Life: Alyx ou um indie feito com SDL) e não salvo: voltar ao PC **não fecha o jogo**; o Big Picture fecha e, se o jogo passou por Big Picture na detecção, o log mostra `Fechar Big Picture: janela em tela cheia não é da Steam, mantida aberta`. Resultado: ______
- [ ] Com o ajuste **desligado**: o Big Picture fecha, a Steam fica aberta (`Steam: mantida aberta (desligado nos ajustes)`). Resultado: ______
- [ ] Desligar o ajuste, fechar e reabrir o Console Mode e iniciar uma sessão Big Picture: a preferência continua desligada e a Steam fica aberta. Resultado: ______
- [ ] Com o Steam aberto e o estado do jogo indisponível no Registro (valor `RunningAppID` ausente ou ilegível): a Steam fica aberta e o log informa que não foi possível verificar se há jogo em execução. Resultado: ______
- [ ] Steam **já fechada** antes de voltar: nada é aberto nem pedido (`Steam: não estava aberta`); a Steam não é iniciada de novo por engano. Resultado: ______
- [ ] Lançador Playnite ou Modo Xbox: a Steam não é tocada. Resultado: ______
- [ ] Janelas de jogo, chat/popups da Steam e outros aplicativos não recebem o pedido de fechamento da janela principal. Resultado: ______
- [ ] Se o Big Picture demorar a fechar (travado), a restauração da mesa continua e termina normalmente (o log mostra `Big Picture ainda aberto`). Resultado: ______

## 3c. Controle da TV: Google TV / Android TV (issue #75)

### Volta na 1.7.1 (#207)

- [ ] Sistema mostra de novo a categoria **TV**; o direcional e o mouse chegam nela e nas outras sem buracos. Resultado: ______
- [ ] Com a TV configurada na 1.6 (ou no Legacy): o `config.json` mantém o bloco `tv`, a sessão liga a TV e troca a entrada, e a volta a coloca em espera se a opção estiver ligada (o log tem "TV: ligar" / "TV: desligar"). Resultado: ______
- [ ] Com um **Comando de entrada** próprio (ex.: `am start -n com.smartdevice.livetv/skyworth.skyworthlivetv.osd.ui.mainActivity.LiveTvScreenActivity` numa Coocaa/Skyworth): a TV vai para a entrada do PC. Resultado: ______

Pré-condições: TV Google TV / Android TV na mesma rede do PC, com **Depuração USB** (ou "Depuração pela rede") ativada nas Opções do desenvolvedor; Ajustes → TV → *Google TV / Android TV* com o IP e a entrada HDMI do PC.

- [ ] **Testar agora** na primeira vez: a TV pede "Permitir depuração"; com "Sempre permitir" + "Permitir", a TV acorda e vai para a entrada do PC. O status mostra sucesso. Resultado: ______
- [ ] **Testar agora** de novo: não pede mais permissão; com a TV em espera, ela liga e troca a entrada. Resultado: ______
- [ ] Recusar o pedido na TV (ou esperar 60 s): o status explica que a TV não autorizou este PC. Resultado: ______
- [ ] IP errado / TV fora da rede: o status diz que a TV não respondeu, em poucos segundos. Resultado: ______
- [ ] TV acessível pela rede, mas sem responder ao teste ADB: o status informa o limite de 90 s e o botão **Testar agora** volta a ficar disponível. Resultado: ______
- [ ] **Jogar agora** com a TV em espera: ela liga, troca para o PC e o modo console segue normal. O log tem `TV: ligar (androidTv) ok`. Resultado: ______
- [ ] Com a TV desligada da tomada: o modo console não trava; o log tem `TV: ligar ... falhou` e o fluxo segue (a TV não aparece, o app avisa como antes). Resultado: ______
- [ ] TV que some da rede em espera + **MAC** preenchido: o log mostra `enviando Wake-on-LAN` e a TV liga (com "Ligar pela rede" ativo na TV). Resultado: ______
- [ ] **Colocar a TV em espera ao restaurar** ligado: ao sair do Big Picture, a mesa volta e depois a TV entra em espera. Desligado (padrão): a TV continua ligada. Resultado: ______
- [ ] TV que ignora a tecla HDMI: preencher **Comando da entrada** faz a troca funcionar. Resultado: ______
- [ ] Escolher "Não controlar": os campos somem e nada é enviado à TV, e **Jogar agora** não demora mais do que antes (nenhuma linha `TV:` no log). Resultado: ______
- [ ] O arquivo `adbkey.pem` na pasta de dados começa com `dpapi:` (não com `-----BEGIN`). Copiar a pasta de dados para outro usuário do Windows: o log mostra "chave ADB de outro usuário/PC; criando outra" e a TV pede permissão de novo. Resultado: ______
- [ ] TV desligada da tomada: **Jogar agora** espera no máximo ~30 s pela TV e segue (o log mostra o tempo). Resultado: ______

## 3d. Configurações no modo Console

- [ ] Em Sistema, as configurações do modo PC também estão disponíveis: caminho do Playnite, fechar a Steam, Android TV, FPS personalizado, atalhos, diagnóstico do controle, tutorial e pasta de dados. Resultado: ______
- [ ] Configurar, alterar e remover os atalhos de abrir o app, menu da sessão e voltar ao PC; uma combinação em conflito mostra o mesmo erro do modo PC. Durante a captura, os botões não navegam nem iniciam uma sessão. Resultado: ______
- [ ] Na captura, apertar e soltar B/○ sozinho cancela sem alterar o atalho; B/○ de novo fecha o editor e devolve o foco à configuração. B/○ junto com outro botão ainda pode ser salvo como combinação, mas B/○ sozinho não é um atalho válido. Teclado e mouse também conseguem abrir e fechar o editor sem acionar opções atrás dele. Resultado: ______
- [ ] Alterar uma configuração no modo Console, trocar para PC e reabrir o app: o valor permanece igual nas duas interfaces. Resultado: ______
- [ ] Selecionar e limpar o caminho do Playnite; cancelar o seletor mantém o valor anterior. Resultado: ______
- [ ] Configurar a Android TV no modo Console: endereço, MAC opcional, entrada HDMI, comando da entrada e espera ao restaurar; Testar agora mostra o resultado e libera o botão após erro ou timeout. Resultado: ______
- [ ] Selecionar FPS personalizado e digitar o limite; o modo PC mostra o mesmo valor. Sem RTSS disponível, a configuração respeita a mesma indisponibilidade das duas interfaces. Resultado: ______
- [ ] Copiar o diagnóstico do controle, abrir a pasta de dados e rever o tutorial no modo Console; ao voltar, o foco continua em uma opção visível. Resultado: ______
- [ ] Passar o mouse sobre categorias, opções, abas e cards: o realce aparece e some suavemente (sem cinza brusco), e o texto não fica apagado ao clicar; clicar afunda o item de leve. Trocar de categoria acende a barra verde e o nome com transição. Resultado: ______
- [ ] Desativar uma opção (ex.: atalho de toque curto sem atalho Home) a deixa esmaecida e sem realce. Menu da sessão: as mesmas linhas e cards continuam legíveis no tema claro. Resultado: ______

## 4. Regressões

- [ ] Interface Desktop: mapa de telas, `Segmented`, chips, tour de 3 passos e Ajustes continuam como antes. Resultado: ______
- [ ] O tour **não** aparece na interface Console na primeira execução. Resultado: ______
- [ ] Prompt "Está vendo esta tela?" na TV continua respondendo a A/B do controle e a Esc. Resultado: ______
- [ ] Fechar a janela durante a sessão vai para a bandeja; fora da sessão fecha o app. Menu da bandeja: Mostrar, Entrar, Restaurar, Sair. Resultado: ______
- [ ] Atualização: com uma release mais nova no GitHub, o aviso aparece nas duas interfaces (na Console, como banner no topo). Resultado: ______
- [ ] Atalho "Console Mode 1 Click" e `--tray` no início do Windows continuam funcionando. Resultado: ______

## Áudio com código próprio (issue #91)

Pré-condições: 1.6 instalada por cima da 1.5, com a configuração da 1.5 (saída de áudio escolhida).

- [ ] Ajustes → Saída de áudio lista as mesmas saídas que na 1.5, com os mesmos nomes, e as desativadas aparecem com o sufixo "[Desabilitado]". Resultado: ______
- [ ] A saída que já estava escolhida na 1.5 continua selecionada depois de atualizar (o ID salvo é o mesmo). Resultado: ______
- [ ] Entrar no modo console com uma saída fixa (ex.: HDMI da TV): o som passa para ela, inclusive em apps de chamada (papel "comunicações"). O log mostra `Áudio: saída padrão = …`. Resultado: ______
- [ ] Se a troca de saída falhar (ex.: o dispositivo some no meio), a sessão continua e o log mostra `Áudio: não foi possível trocar para …`; a mesa não é desfeita. Resultado: ______
- [ ] "A que aparecer ao conectar (TV)" com a TV começando **desligada**: quando a TV liga, o som vai para o HDMI dela. Resultado: ______
- [ ] Uma saída **desabilitada** em Configurações → Som: escolhê-la liga a saída e o som vai para ela. Resultado: ______
- [ ] No menu da sessão, confirmar o volume inicial do Windows. Entrar na edição com A / ✕, ajustar com ◀ / ▶, testar mudo com X / □ e sair da edição com B / ○.
- [ ] Ao restaurar a mesa, o som volta para a saída de antes do modo console. Resultado: ______

## Restaurar a mesa: posições das telas

Pré-condições: pelo menos 3 telas (a TV desligada na mesa normal, mais duas telas empilhadas ou lado a lado, p. ex. uma ultrawide com outra logo abaixo, alinhadas à esquerda); anote o mapa em Configurações → Sistema → Tela antes de começar.

- [ ] Estratégia "Desconectar": **Jogar agora** e depois **Voltar ao PC** (botão, menu da sessão e tray): o mapa em Configurações → Sistema → Tela volta **idêntico** ao anotado (cada tela no mesmo lugar, mesma tela principal, a TV desligada como antes). Resultado: ______
- [ ] O `consolemode.log` mostra a ordem `Telas: desativar <TV>` **antes** de `Telas: layout restaurado => 0` e não tem `posições fora do backup`. Se tiver, o texto diz quais telas e em qual tentativa a restauração acertou. Resultado: ______
- [ ] Repetir 3 vezes seguidas: o layout não deriva a cada ciclo. Resultado: ______
- [ ] TV que já estava ligada (como tela estendida) antes da sessão: depois de voltar, ela continua ligada no mesmo lugar. Resultado: ______
- [ ] Se uma das telas originais não voltar (cabo solto): o log diz que a tela de jogo ficou ligada e o PC não fica sem imagem. Resultado: ______

## Ícones da área de trabalho (issue #30)

Pré-condições: área de trabalho com **Organizar ícones automaticamente** desligado (clique direito → Exibir) e ícones espalhados em lugares fáceis de reconhecer (alguns no meio da tela, um no canto direito); de preferência a TV não sendo a tela principal na mesa normal.

- [ ] Ajustes → **Devolver os ícones da área de trabalho ao lugar** ligado (padrão): **Jogar agora** e **Voltar ao PC**: os ícones voltam exatamente onde estavam, mesmo que o Windows os tenha embaralhado durante a sessão. O log mostra `Ícones da área de trabalho: N posições salvas` e depois `… M reposicionados`. Resultado: ______
- [ ] O retorno ao PC não fica mais lento: os ícones voltam alguns segundos depois da mesa, sem travar a janela. Resultado: ______
- [ ] Um atalho criado na área de trabalho durante a sessão fica onde o Windows o pôs; um apagado durante a sessão não causa erro. Resultado: ______
- [ ] Com a opção desligada (Ajustes e aba Sistema do modo Console): o log não mostra nada sobre ícones e nada é movido. Resultado: ______
- [ ] Com **Organizar ícones automaticamente** ligado: o log mostra `organização automática ligada; posições não salvas` e o Windows arruma os ícones sozinho. Resultado: ______
- [ ] Explorer reiniciado durante a sessão (Gerenciador de Tarefas → Reiniciar): voltar ao PC não trava nem dá erro. Resultado: ______

## Telas com código próprio (issue #91)

Pré-condições: 1.6 instalada por cima da 1.5, com a configuração da 1.5 (tela de jogo e telas a esconder escolhidas). Anote antes, na 1.5, como o mapa de telas aparece, para comparar.

### Lista e identidade

- [ ] O mapa de telas mostra os mesmos monitores que na 1.5, com os mesmos nomes, resoluções e posições, inclusive a TV **desligada/desconectada**. Resultado: ______
- [ ] A tela de jogo e as telas a esconder que já estavam salvas continuam marcadas (o ID estável é o mesmo). Resultado: ______
- [ ] A lista de resoluções de cada tela continua igual. Resultado: ______
- [ ] Com telas **clonadas** (duas no mesmo ponto 0,0), só a principal do Windows aparece como principal. Resultado: ______

### Sessão com "Desconectar"

- [ ] TV começando **desligada**: "Jogar agora" liga a TV, ela vira a principal e as telas da mesa desligam. O log mostra `Telas: ativar …` e `Telas: desativar …` com `=> 0`. Resultado: ______
- [ ] Resolução/Hz salvos para a TV são aplicados. Resultado: ______
- [ ] Ao sair do Big Picture/Playnite, a mesa volta **exatamente** como estava: mesmas telas, principal, posições e resoluções. O log mostra `Telas: layout restaurado => 0`. Resultado: ______
- [ ] Monitor **girado (retrato)**: depois de restaurar, ele volta girado, na mesma posição e resolução (ex.: 1080×1920 a 90°). O `backup_monitores.cfg` guarda `DisplayOrientation=1` para ele. Resultado: ______
- [ ] Repetir a sessão 3 vezes seguidas: nenhuma tela troca de nome (\\.\DISPLAYn) nem de posição entre uma sessão e outra. Resultado: ______
- [ ] Com a TV já **ligada** antes de começar: mesmo resultado. Resultado: ______

### Outras estratégias

- [ ] "Cortinas pretas": as telas da mesa ficam pretas e voltam ao restaurar. Resultado: ______
- [ ] "Desligar por DDC/CI" (monitor com DDC/CI ligado no menu dele): as telas da mesa apagam e voltam a acender ao restaurar. Resultado: ______

### Aplicativo personalizado

- [ ] RetroArch: em Ajustes → Ao entrar no modo console, escolher "Aplicativo personalizado", Procurar… e selecionar `retroarch.exe` (argumentos vazios). Iniciar: as telas trocam como nos outros modos, o RetroArch abre na TV e na frente. O resumo e a tela da sessão mostram "RetroArch". Resultado: ______
- [ ] Argumentos: com `--fullscreen` (ou o argumento equivalente do app), o app abre em tela cheia; a pasta de trabalho é a do exe (o RetroArch acha os cores e a configuração). Resultado: ______
- [ ] Fechar o app escolhido restaura a mesa sozinho em poucos segundos (log: `Loop: processo … fechou`). Resultado: ______
- [ ] Launcher intermediário que abre outro processo e fecha (ex.: um atalho/launcher de jogo): com o nome do processo real em "Processo a acompanhar", a sessão continua depois que o launcher fecha e só restaura quando o processo real fecha. Resultado: ______
- [ ] "Processo a acompanhar" com um nome que nunca aparece: depois de ~90 s o log mostra `não apareceu`, a mesa **não** volta sozinha, e segurar Start + Select (ou o menu da bandeja) restaura. Resultado: ______
- [ ] Caminho inválido (exe apagado ou renomeado depois de escolhido) ou nenhum app escolhido: Iniciar mostra o aviso e nada muda nas telas. Resultado: ______
- [ ] Na interface Console, a linha "Aplicativo a abrir" aparece só com esse modo escolhido e abre o seletor de arquivos. Resultado: ______

### Janelas e recuperação

- [ ] Big Picture ou Playnite abrindo na tela errada é movido para a TV. Resultado: ______
- [ ] Playnite lento para abrir (troca a janela de carregamento pela principal): o app não volta ao PC sozinho e só restaura a mesa quando o Playnite fecha. Resultado: ______
- [ ] Fechar o app no meio da sessão e abrir de novo: "Restaurar setup" traz a mesa de volta a partir do backup. Resultado: ______
- [ ] Um backup da mesa feito pela 1.5 (sessão iniciada na 1.5, app atualizado antes de restaurar) é restaurado pela 1.6. Resultado: ______

## Regressão: DualShock e navegação entre painéis do menu

- [ ] DualShock 4 por USB, sem DS4Windows/Steam Input: na tela Console, D-pad e analógico movem o foco; ✕ confirma, ○ volta e L1/R1 trocam abas. Resultado: ______
- [ ] Repetir por Bluetooth e com Steam Input/DS4Windows ligado: cada toque produz uma única ação, sem movimento em repouso. Resultado: ______
- [ ] Com um Xbox também conectado, repetir a navegação com o DualShock. Resultado: ______
- [ ] Reconectar o DualShock com a tela Console aberta: a navegação volta a responder. Resultado: ______
- [ ] **DualSense (PS5) por Bluetooth**, sem Steam Input/DS4Windows e com o jogo/Big Picture em foco: Select + Y (Create + △) abre o overlay e, nele, D-pad, ✕, ○ e □ respondem. Repetir por USB. Resultado: ______
- [ ] O `consolemode.log` tem, por controle Sony, uma linha `Controle: HID DualSense: relatório 0x.. com N bytes (descritor declara M)`. Se o menu não responder, essa linha (e `relatório 0x.. não reconhecido`, se houver) diz o motivo. Resultado: ______
- [ ] Durante o jogo, abrir o painel com Share + △, expandir com L1 / R1 e usar → para ir ao primeiro cartão de janela. Confirmar a janela com ✕.
- [ ] No primeiro cartão de uma coluna, ← retorna à opção lateral de origem; ↑/↓ e ←/→ navegam pelos demais cartões, inclusive com rolagem. Resultado: ______
- [ ] Com seletor de sessão ou confirmação de fechamento aberto, as direções ficam dentro do diálogo. Sem janelas abertas, → não perde o foco. Resultado: ______
- [ ] Com **3 ou mais janelas** abertas (uma linha de cartões): → e ← percorrem a linha cartão a cartão; → no último cartão não faz nada (não pula para outro lugar); ← no primeiro volta à opção lateral de origem. Com várias linhas: → e ← ficam na linha do cartão. Resultado: ______
- [ ] Os cartões não exibem o botão X no canto. Quadrado/Delete continuam pedindo confirmação para fechar a janela selecionada. Resultado: ______
- [ ] A logo fornecida do ControlFS aparece no painel fixo do overlay, tanto instalado quanto ausente, inclusive no aplicativo publicado. Resultado: ______
- [ ] Com overlay aberto ou outro aplicativo em primeiro plano, a tela Console ao fundo não reage ao DualShock. Resultado: ______

## Ajustes da interface Console: controle e atalhos

### Layout dos botões

- [ ] Abra **Sistema > Controle > Layout dos botões** com um controle conectado.
- [ ] Em **Automático**, confirme que os símbolos acompanham o controle Xbox ou PlayStation conectado.
- [ ] Selecione **Xbox** e confirme que a prévia e as dicas usam A, B, X, Y, LB e RB.
- [ ] Selecione **PlayStation** e confirme que a prévia e as dicas usam ✕, ○, □, △, L1 e R1.
- [ ] Feche e abra o app; confirme que a escolha manual continua salva.
- [ ] Com dois tipos de controle disponíveis, troque o controle conectado em **Automático** e confirme que os símbolos acompanham o novo controle.
- [ ] Abra o menu da sessão e confirme que as dicas também respeitam o layout escolhido.

### Atalhos

- [ ] Abra cada um dos três atalhos com A e confirme que os cartões ficam legíveis em 1920×1080 e em uma janela de 960×760.
- [ ] Navegue entre **Definir/Alterar**, **Remover** e **Voltar** usando apenas o controle; confirme que o foco visível acompanha cada ação.
- [ ] Grave uma combinação, solte os botões e confirme que o valor aparece no cartão e na linha de Ajustes.
- [ ] Durante a gravação, pressione B/○ sozinho e confirme que a captura é cancelada sem alterar o atalho.
- [ ] Tente usar uma combinação já atribuída e confirme que a mensagem de conflito aparece inteira e não corta os botões.
- [ ] Reduza a altura da janela e confirme que o editor rola até **Voltar**, sem esconder os cartões.
- [ ] Feche o editor durante uma captura e confirme que ela para; reabra-o e confirme que nenhum botão fica preso em captura.

## Contador de FPS (RTSS)

Pré-requisito: RivaTuner Statistics Server instalado, com "Show On-Screen Display" ligado; MSI Afterburner aberto com o OSD dele ligado.

- [ ] Sem o RTSS instalado, a linha "Contador de FPS" não aparece no menu da sessão e o cartão em Ajustes fica desabilitado.
- [ ] Na prévia (menu aberto fora de uma sessão), a linha não aparece.
- [ ] Config nova: o estilo é "Afterburner (não mexer)" e o OSD do Afterburner aparece normal na sessão.
- [ ] Em sessão, A na linha "Contador de FPS" abre a lista de ajustes do contador. A em "Estilo" alterna Afterburner → Desligado → Apenas FPS → Compacto → Detalhado → Personalizado → Afterburner, e o jogo muda na hora; a lista continua aberta com o foco na mesma linha.
- [ ] Na lista do contador, Tamanho, Posição, Fundo em card e Cor mudam o contador na hora; com Personalizado aparecem "Tudo em uma linha" e os itens (com ✓ nos ligados), e A liga/desliga cada um. B fecha a lista e volta para a linha do contador. Os ajustes ficam salvos e aparecem iguais em Ajustes.
- [ ] Desligado: nada na tela, nem o nosso nem o do Afterburner (no máximo um piscar rápido do Afterburner de vez em quando).
- [ ] Compacto / Detalhado / Personalizado: só o nosso aparece; o do Afterburner fica escondido.
- [ ] Afterburner: o nosso some e o do Afterburner volta em até 1 s.
- [ ] Ajustes → Contador de FPS → Personalizado: marcar/desmarcar API, FPS e tempo de quadro, "Tudo em uma linha" e a cor muda o contador no jogo na hora (com a sessão ativa).
- [ ] Personalizado sem nenhum item marcado ainda mostra o FPS.
- [ ] Com o RTSS fechado, ligar Compacto abre o RTSS e o contador aparece.
- [ ] Voltar ao PC: o nosso some e o do Afterburner volta.
- [ ] A escolha e o layout ficam salvos para a próxima sessão.
- [ ] Com Compacto (ou outro estilo nosso) já salvo em Ajustes, iniciar a sessão: o contador aparece e o do Afterburner some sem precisar mexer na linha do menu.

### Card, tamanhos e dados do PC (1.6.1)

- [ ] Apenas FPS / Compacto / Detalhado aparecem dentro de um card escuro, translúcido e de cantos arredondados, com uma folga em volta do texto; o card acompanha o tamanho do texto (não cobre a tela toda nem o OSD de outro programa).
- [ ] Posição "A do RTSS": o card fica na posição do OSD escolhida no RTSS.
- [ ] Posição em cada um dos quatro cantos: o contador vai para aquele canto da tela, com e sem o card, e não sai da tela nos cantos da direita e de baixo.
- [ ] "Fundo em card" desligado: o texto volta a ficar direto sobre o jogo, sem fundo.
- [ ] Tamanho Pequeno / Médio / Grande muda o tamanho de todo o contador na hora; no Grande o texto continua nítido e as unidades (FPS, %, GHz) ficam alinhadas na base dos números.
- [ ] Compacto: uma linha com FPS, CPU %, GPU % e RAM %; os números não fazem o texto "pular" quando mudam de 2 para 3 dígitos.
- [ ] Detalhado: FPS, tempo de quadro e API na primeira linha; CPU (uso e clock), GPU (uso, clock e °C), VRAM (usada / total) e RAM (usada / total) em linhas alinhadas.
- [ ] Os valores batem com o Gerenciador de Tarefas (CPU %, velocidade, GPU %, memória dedicada, temperatura da GPU) e atualizam a cada ~1 s.
- [ ] No primeiro segundo os valores aparecem como "--" e depois são preenchidos.
- [ ] Notebook com GPU integrada + dedicada: os dados de GPU são da placa que está rodando o jogo.
- [ ] GPU cujo driver não informa temperatura ou clock: esses itens simplesmente não aparecem (sem "0 MHz").
- [ ] Personalizado: marcar/desmarcar cada item do PC (uso/clock da CPU, RAM, VRAM, uso/clock/temperatura da GPU) muda o contador na hora; com "Tudo em uma linha" ligado, fica tudo numa linha.
- [ ] Config salva na 1.6.0 com "Compacto": depois de atualizar, aparece "Apenas FPS" e o jogo mostra só o FPS.
- [ ] Voltar ao PC com Compacto/Detalhado: o contador some e não volta sozinho segundos depois.
- [ ] Uso de CPU do Console Mode com Detalhado ligado continua baixo (Gerenciador de Tarefas, < 1%).

## Minimizar para a bandeja

- [ ] Ajustes → "Minimizar para a bandeja" vem desligado; minimizar deixa a janela na barra de tarefas, como antes.
- [ ] Ligado: minimizar (botão da barra de título, Win+Down ou clique no ícone da barra de tarefas) tira o app da barra de tarefas e do Alt+Tab; o ícone continua nos ícones ocultos.
- [ ] Clique no ícone da bandeja (ou "Mostrar janela" no menu dele) traz a janela de volta, no mesmo tamanho e posição, com foco.
- [ ] Com a janela maximizada antes de minimizar, ela volta maximizada.
- [ ] Interface Console → Sistema: a linha "Minimizar para a bandeja" alterna Ligado/Desligado e o modo PC mostra o mesmo valor; o valor fica salvo ao reabrir o app.
- [ ] Com a sessão ativa e a opção ligada, minimizar e reabrir pela bandeja continua funcionando; o atalho do controle para abrir o app também traz a janela de volta.
- [ ] Fechar no X (sem sessão ativa) continua fechando o app, com a opção ligada ou desligada.

## Testar controle: Guide, códigos HID e bateria (#227)

- [ ] Controle Xbox: em Testar controle, segurar o botão Xbox faz a linha "XInput #0" mostrar "(Guide)". Resultado: ______
- [ ] Controle de outra marca (Amazon Luna, 8BitDo…): aparecem linhas "HID <vid:pid> …" por coleção, com "botão central = …" ou "sem botão central padrão", e cada botão segurado aparece em "apertado: …" com o código (ex.: "Button 13", "Consumer 0x223 (AC Home)"). Copiar diagnóstico leva essas linhas. Resultado: ______
- [ ] A lista de dispositivos termina com "Bateria <fonte>: …" de cada fonte e "← mostrada" na que aparece no canto da tela. Resultado: ______
- [ ] Fechar o Testar controle: o log não mostra erro, e o atalho do botão central continua funcionando depois. Resultado: ______

## Botão central de outras marcas (#226, issue #217)

- [ ] Controle que não é Xbox nem PlayStation (Amazon Luna, 8BitDo, Stadia…), com o atalho para abrir o Console Mode no botão Xbox (padrão): o log tem "Controle: lendo o botão central pelo HID (<vid:pid>, …)" e segurar o botão central com o app na bandeja abre o modo console. Resultado: ______
- [ ] Se o log disser "…mas o Windows não deixa ler esse dispositivo" ou não falar do botão central: anotar o vid:pid e mandar o diagnóstico do Teste de controle. Resultado: ______
- [ ] Gravar um atalho novo (Sistema → Controle) apertando só o botão central desse controle: fica gravado como o botão Xbox. Resultado: ______
- [ ] Controle Xbox e controle PlayStation: o botão Xbox/PS continua funcionando como antes, e o teclado e o mouse não são lidos (nenhuma linha de botão central para eles no log). Resultado: ______

## Bateria dos controles Bluetooth (#225, issue #224)

- [ ] Controle Bluetooth que não é PlayStation (Amazon Luna, Xbox por Bluetooth, 8BitDo…): a bateria no canto da tela é a mesma de Configurações → Bluetooth (pode levar até 30 s para atualizar). O log tem "Controle: bateria pelo Bluetooth do Windows: <nome> (<vid:pid>) <n>%" uma vez. Resultado: ______
- [ ] Diagnóstico (Copiar diagnóstico / relatório de feedback): o controle Bluetooth mostra a mesma bateria. Resultado: ______
- [ ] DualSense ou DualShock 4 por Bluetooth: a bateria continua a do próprio controle (sem "~"), como antes. Resultado: ______
- [ ] Controle com fio ou com receptor USB: a bateria continua como antes (ou não aparece, sem bateria). Resultado: ______

## Nomes das categorias do Sistema (#221, issue #219)

- [ ] Idioma alemão, janela pequena (~1100 px) e tela cheia na TV: em Sistema, "Beim Starten des Konsolenmodus" e "Tastenkombination, Hilfe und Daten" aparecem inteiros, sem "…". O mesmo em francês ("Autres applications du développeur"). Resultado: ______
- [ ] Português e inglês: as categorias continuam numa linha só, a barra verde fica alinhada com o nome, e as opções à direita continuam legíveis (os valores longos quebram em duas linhas como antes). Resultado: ______

## Marcar o iniciador com A, não com o foco (#218, issue #217)

- [ ] Início com Playnite escolhido: RB (ou Page Down) para Sessão e LB (ou Page Up) de volta. O Playnite continua escolhido na Início e em Sistema → Ao entrar no modo console → Abrir. O mesmo indo até Sistema e voltando. Resultado: ______
- [ ] Andar pela fileira com o direcional (ou o mouse por cima) só aumenta o bloco focado: o selo ✓, a barra e o título grande ficam no marcado. A (ou um clique) num bloco o marca e leva o foco ao Jogar agora; o Jogar agora abre o marcado. Resultado: ______
- [ ] Com **Entrar ao conectar um controle** ligado e o app na bandeja: ligar o controle começa a sessão, e o log tem "Controle conectado: …; auto-start sim" sem nenhum "Unhandled". Com a janela aberta: "auto-start não", também sem erro. Resultado: ______

## Esconder os ícones da área de trabalho na sessão (#214, issue #210)

- [ ] Ligado, numa sessão de verdade na TV: os ícones não aparecem na TV em nenhum momento depois que a sessão começa (nem atrás do iniciador) e voltam nas telas da mesa ao voltar ao PC. Resultado: ______
- [ ] Ligado, com os ícones já escondidos antes (botão direito → Exibir → Mostrar ícones desmarcado): continuam escondidos depois da sessão. Resultado: ______
- [ ] Junto com **Devolver os ícones ao lugar**: os ícones voltam visíveis e nas posições de antes. Resultado: ______
- [ ] Fechar o Console Mode à força no meio da sessão e abrir de novo: os ícones aparecem de novo (log "Ícones da área de trabalho: visíveis de novo"). Resultado: ______
- [ ] Desligado (padrão): nada muda nos ícones. Resultado: ______

## Resolução da TV a 59/60 Hz (#212)

- [ ] TV como tela de jogo com 2560x1440 @ 60 Hz em Sistema: a sessão começa e a TV muda de resolução **uma vez só** (sem apagar duas ou três vezes). O log tem "Telas: ... em 2560x1440@59 (pedido 2560x1440@60)" ou "@60", e nenhum "Não foi possível aplicar". Resultado: ______
- [ ] O mesmo com 3840x2160 @ 60 e com "Não alterar": nada muda para pior. Resultado: ______
- [ ] Perfil por jogo salvo com @60: abrir o jogo com a TV já em @59 não faz a TV piscar. Resultado: ______

## Comando na TV ao voltar ao PC (#213, issue #209)

- [ ] Android TV configurada, **Comando ao voltar ao PC** = `input keyevent 3`, espera desligada: ao voltar ao PC a TV vai para a tela inicial e continua ligada. O log tem "TV: voltar ao PC (androidTv) ok". Resultado: ______
- [ ] O mesmo com a espera ligada: a TV vai para a tela inicial e depois entra em espera. Resultado: ______
- [ ] Comando vazio e espera ligada: igual à 1.6 (só a espera). Comando vazio e espera desligada: nada é enviado (nenhuma linha "TV: voltar ao PC" no log). Resultado: ______
- [ ] Com o comando de outra entrada (ex.: o `am start …` da Skyworth do PLEXX-DE para a HDMI dele), a TV troca para ela ao voltar ao PC. Resultado: ______

## Interface Console no estilo console (1.7.0)

### Início
- [ ] Os iniciadores aparecem numa fileira no topo (Steam Big Picture, Playnite se instalado, modo Xbox), cada um com sua cor e ícone; o que abre hoje tem o selo ✓ verde no canto e uma barra verde embaixo, e os outros ficam mais apagados.
- [ ] Logos oficiais nos blocos: Steam Big Picture com o logo da Steam, Playnite com o do Playnite e modo Xbox com o do app Xbox, nítidos na TV 4K (sem serrilhado nem borrão). Aplicativo personalizado mostra o ícone do `.exe` escolhido e troca ao escolher outro; Playnite troca ao escolher outra pasta. Sem a Steam ou o app Xbox instalado, o bloco mostra o ícone genérico de antes, sem bloco vazio. Resultado: ______
- [ ] Com o controle, subir do Jogar agora chega na fileira; o bloco focado cresce e ganha o contorno branco, sem cortar nos vizinhos nem no topo.
- [ ] Andar pela fileira não troca o iniciador (desde a 1.7.1, #218): só A ou um clique marca; o selo, a barra e o título grande ficam no marcado, e a escolha aparece igual em Sistema → Ao entrar no modo console → Abrir e no modo PC.
- [ ] A num iniciador (ou um clique) só marca aquele iniciador, sem abrir nada; com A o foco desce para o Jogar agora, e é ele que abre.
- [ ] Fonte Inter: os textos da interface Console e do menu da sessão usam a Inter (o "a" e o "g" de dois andares mudam de cara em relação à Segoe), em negrito de verdade no título e no Jogar agora, sem aparência borrada de negrito sintético. Conferir também no **portátil**: se a fonte não carregar, o app cai na Segoe UI sem quebrar. O modo PC continua com a Segoe UI.
- [ ] Russo: o cirílico aparece na Inter, sem misturar fontes no meio da palavra.
- [ ] A linha embaixo do título mostra a resolução da tela de jogo e depois áudio, FPS, HDR e VRR quando ligados, separados por "·", e atualiza ao mudar cada um.
- [ ] Sem tela de jogo escolhida, o texto pede para escolher a tela e Jogar agora fica desativado.
- [ ] O botão redondo ao lado de Jogar agora abre a aba Sessão.
- [ ] Com capas da Steam como fundo, as capas aparecem mais à direita e o lado esquerdo e a parte de baixo ficam escuros; o texto continua legível. Com imagem própria e sem fundo também.
- [ ] Nomes longos (alemão, russo) não estouram: o título corta com reticências numa linha.

### Barra do topo e dicas
- [ ] As abas ficam à esquerda, ao lado do ícone, com LB/RB (L1/R1) em volta; o relógio continua à direita.
- [ ] A barra de dicas embaixo não mostra mais LB/RB "Abas"; as outras dicas continuam.

### Sistema
- [ ] Ao abrir a aba, o foco fica na categoria em uso, com a barrinha verde ao lado e o nome aceso; as outras categorias ficam apagadas.
- [ ] Descer e subir pelas categorias troca as opções da direita na hora, e a lista volta para o topo.
- [ ] A ou direita entra na primeira opção; esquerda ou B volta para a categoria certa (a da barrinha, não a que estiver na mesma altura).
- [ ] Abrir uma escolha (por exemplo Idioma, em App) e voltar com B ou escolhendo: o foco volta para a mesma linha.
- [ ] Atalhos (Controle): abrir o editor e voltar devolve o foco para a linha do atalho.
- [ ] Teste do controle (Atalho, ajuda e dados): ao fechar, o foco volta para a linha.
- [ ] Fundo, imagem do fundo e sons da interface ficam em App; Fechar a Steam ao voltar ao PC fica em Ao entrar no modo console.
- [ ] Campos de texto da TV e do FPS personalizado continuam aceitando digitação e as setas movem o cursor neles.

### Visual geral
- [ ] Blocos e linhas sem borda fina, cantos mais arredondados, Jogar agora em formato de pílula; o contorno branco do foco aparece em tudo, inclusive no menu da sessão.
- [ ] Ajustes rápidos da Sessão aparecem como quadrados do mesmo tamanho, com o texto do valor inteiro (ou em duas linhas).
- [ ] Alto contraste do Windows: textos e foco continuam visíveis.
## Diagnóstico (Ajustes → Atalho, ajuda e dados)

- [ ] Abrir o card "Diagnóstico": o anel de carregamento aparece e, sem travar a janela, o relatório mostra versão e canal (instalado/portátil, estável/teste), Windows com build, e a versão do .NET.
- [ ] Telas: aparecem todas as que o app vê, com resolução @ Hz, HDR ligado/desligado/sem suporte; a tela de jogo vem marcada "game screen" e as que serão ocultadas, "hidden in console mode". Trocar a tela de jogo ou as ocultas e clicar em **Atualizar** muda as marcas.
- [ ] Ligar o HDR no Windows e clicar em **Atualizar**: a tela passa a "HDR on".
- [ ] Áudio: lista as saídas, com a padrão do Windows e a escolhida no app marcadas; com "Ao conectar", nenhuma vem como escolhida.
- [ ] Controles: com um Xbox e um DualSense ligados, os dois aparecem (Xbox / PlayStation); sem nenhum, "(none)".
- [ ] Programas: Steam, Playnite, RTSS e ControlFS com caminho e versão quando instalados, e "not found" quando não; "Launches" mostra o iniciador escolhido.
- [ ] Log: as últimas ~50 linhas do `consolemode.log` aparecem no fim.
- [ ] Nenhum caminho mostra o nome do usuário do Windows (`C:\Users\…\`), nem com Playnite instalado em `%LOCALAPPDATA%`.
- [ ] **Copiar relatório** mostra o aviso de copiado e o texto colado no Bloco de Notas é igual ao da tela.
- [ ] Com uma seção falhando (ex.: sem permissão de leitura do log), ela mostra "unavailable" e o resto do relatório continua aparecendo.

## JoyChromium no menu da sessão (1.7.0, #175, #181)

Pré-condições: um controle conectado; uma sessão em andamento (o menu também abre fora de sessão, como prévia).

- [ ] A Início e Ajustes → Ao entrar no modo console **não** mostram o JoyChromium como iniciador. Resultado: ______
- [ ] Menu da sessão: a linha **Navegador (JoyChromium)** fica fixa logo abaixo do ControlFS, com o ícone do JoyChromium (ou um globo, se ele não estiver instalado). O tour do menu destaca as duas linhas juntas. Resultado: ______
- [ ] Com o JoyChromium instalado, A na linha: o menu fecha e o JoyChromium abre em tela cheia **na tela de jogo** (não no monitor da mesa), e o controle navega nele. Resultado: ______
- [ ] Com o JoyChromium já aberto: A na linha traz o mesmo para a frente em tela cheia, sem abrir outro. Resultado: ______
- [ ] Com o JoyChromium aberto pelo menu, voltar ao PC: a mesa volta e o JoyChromium continua aberto **em janela**, com as mesmas abas. Um JoyChromium que você abriu sozinho na mesa, fora do menu, não é mexido. Resultado: ______
- [ ] Sem o JoyChromium instalado (desinstale antes): A na linha mostra "Baixando… N%", depois "Instalando…" e "Instalado · aperte para abrir"; o próximo A o abre. Sem internet: a linha diz que não deu para instalar e o próximo A abre a página de releases. Resultado: ______
- [ ] Menu da sessão (Select + Y) por cima do JoyChromium: abre, e **Voltar ao jogo** devolve o foco ao navegador. Resultado: ______

## Tirar o ponteiro do mouse do caminho (issue #172, #177)

Pré-condições: a opção **Tirar o ponteiro do mouse do caminho** ligada (é o padrão); mouse conectado.

- [ ] Deixar o ponteiro no meio do monitor da mesa e **Jogar agora** com o Steam Big Picture: quando o Big Picture aparece na TV, o ponteiro vai para o canto inferior direito da TV e continua lá depois que o Big Picture termina de abrir (o log mostra `Ponteiro: estacionado` duas vezes). Resultado: ______
- [ ] O mesmo com Playnite e Aplicativo personalizado. Com o modo Xbox, o ponteiro vai para o canto uns 4 s depois de abrir. Resultado: ______
- [ ] Voltar ao PC: o ponteiro volta exatamente para onde estava no monitor da mesa (log: `Ponteiro: de volta a`). Resultado: ______
- [ ] Desligar a opção (Ajustes ou Sistema → Ao entrar no modo console): o ponteiro não é movido nem ao começar nem ao voltar. Resultado: ______
- [ ] Com **Esconder o ponteiro do mouse** ligado no menu da sessão, nada muda: o ponteiro some e reaparece no canto quando a opção é desligada. Resultado: ______

## Restauração depois de uma queda (CORE-012, #178)

- [ ] Com a TV como tela de jogo e os monitores da mesa desligados pela sessão, fechar o Console Mode à força no Gerenciador de Tarefas (Finalizar tarefa) no meio da sessão. Abrir o Console Mode de novo: as telas da mesa voltam como estavam, o áudio volta, o ponteiro volta para onde estava e aparece o aviso de que a última sessão não terminou direito. Resultado: ______
- [ ] O mesmo, desligando o PC no botão (ou tirando da tomada) no meio da sessão e ligando de novo com o Console Mode iniciando com o Windows: a mesa volta ao entrar no Windows. Resultado: ______
- [ ] Uma sessão normal (voltar ao PC pelo atalho ou pelo menu) não deixa o arquivo `session.json` na pasta de dados, e abrir o app depois não mostra o aviso. Resultado: ______

## Correções da issue #149 (#180)

- [ ] Saída de áudio **A que aparecer ao conectar**, com a TV **já ligada** e o áudio HDMI dela já aparecendo no Windows antes de começar: uns 10 s depois de entrar no modo console, o áudio vai para a TV (log: `Áudio: nenhuma saída nova; usando a saída já ativa da tela de jogo`). Resultado: ______
- [ ] O mesmo com a TV **desligada** antes de começar: o áudio vai para a TV assim que ela liga, como antes. Resultado: ______
- [ ] Com uma soundbar ou receiver que liga junto com a TV: o áudio vai para a soundbar, não para a TV. Resultado: ______
- [ ] Controle que fazia o menu "subir sozinho": o menu fica parado; se o log mostrar `analógico fora do centro desde o início`, o direcional e os botões continuam navegando. Anote o modelo do controle. Resultado: ______
- [ ] Controle normal: o analógico navega como antes (na primeira leitura ele está no centro). Resultado: ______
- [ ] Aba Sessão em espanhol, francês e russo: as legendas dos ajustes rápidos aparecem inteiras, em até duas linhas. Resultado: ______

## Barra de título (#182)

- [ ] Interface Console: nenhuma faixa cinza no topo; o fundo (Aurora, capas ou imagem) vai até a borda da janela, e minimizar, maximizar e fechar aparecem brancos, com realce suave ao passar o mouse e mais forte ao clicar. Resultado: ______
- [ ] Interface Console: arrastar a janela pela área de cima (fora das abas e dos botões) funciona; as abas, o relógio e os botões redondos continuam clicáveis. Resultado: ______

## Playnite com jogo aberto e nomes das telas (#191)

- [ ] Playnite em tela cheia com "Minimizar após iniciar o jogo" ligado (Selene): abrir um jogo pela sessão e jogar mais de 1 minuto. A sessão continua (o log diz "Playnite escondeu a janela (jogo aberto); a sessão continua"); ao fechar o jogo o Playnite volta na TV ("voltou a mostrar a janela") e a sessão segue. Resultado: ______
- [ ] Fechar o Playnite depois disso encerra a sessão e a mesa volta como estava ("Restore: concluído com sucesso", sem "Não foi possível desconectar"). Resultado: ______
- [ ] Com a TV como tela de jogo e os dois monitores da mesa desligados pela sessão, abrir e encerrar várias sessões seguidas. Se o log mostrar "Telas: a tela de jogo passou de … para …", a resolução da TV é aplicada, o jogo abre na TV e a volta religa os monitores da mesa nas posições certas (o log da volta mostra "telas com outro nome desde o backup"). Resultado: ______

## Foco volta para a linha depois de uma lista (#196)

- [ ] Sistema, com o controle: descer até uma opção que não seja a primeira (ex.: Como desligar as outras telas), abrir com A, escolher outro valor com A. O foco fica nessa mesma opção. Fechar outra lista com B também volta para a linha dela. Resultado: ______
- [ ] Sessão: Saída de áudio e Resolução, escolhendo um valor ou fechando com B: o foco volta para o ajuste, não para a primeira tela. Resultado: ______
- [ ] Com o mouse: clicar numa opção, escolher um valor; a lista fecha e a página não pula. Resultado: ______

## Tour que avança sozinho (#194)

- [ ] Sem tocar em nada, o tour passa por todas as paradas sozinho: cada uma fica o tempo de ler (de 7 a 16 s), a barra embaixo do cartão enche nesse tempo, e a última fecha o tour e volta para o Início (reabrir o app não mostra o tour de novo). Resultado: ______
- [ ] A (ou ✕), Voltar e um clique em Próximo agem na hora, e a parada nova começa a barra do zero. B (ou ○) e Pular tutorial fecham o tour e a barra para. Resultado: ______
- [ ] Com o app em segundo plano (Alt + Tab para outra janela), a parada não avança; ao voltar, ela conta o tempo de novo. Resultado: ______
- [ ] Com controle de PS5: o tour avança sozinho mesmo que os botões não respondam nele. Anotar se ✕ e ○ funcionam no tour. Resultado: ______

## Remover um app pelo bloco da Início (#198)

- [ ] Com dois apps adicionados pelo **+**: foco num deles, **☰** (ou OPTIONS) abre o menu com o nome do app, **Remover da Início** e **Cancelar**. **Remover da Início** tira o bloco (e do `config.json`); **Cancelar** ou B fecham sem mudar nada. Resultado: ______
- [ ] O botão direito do mouse no bloco abre o mesmo menu. Resultado: ______
- [ ] Removendo o app que estava escolhido para abrir, o Steam Big Picture passa a ser o escolhido; removendo outro, o escolhido não muda. Resultado: ______
- [ ] **☰** num bloco da Steam, do Playnite ou do modo Xbox, ou no botão **Jogar agora**, continua começando a jogar. Com uma sessão ativa, o menu não abre. Resultado: ______
- [ ] Tour, parada dos iniciadores: o texto mostra o botão certo (☰ no Xbox, OPTIONS no PlayStation). Resultado: ______

## Legacy e rascunho da 1.7.0 (#200, #201, #202)

Com o rascunho da release aberto no GitHub (só o dono vê), baixar os quatro arquivos.

- [ ] Com a beta instalada e aberta: o app **não** oferece a 1.7.0 enquanto ela é rascunho (Sistema → App → Verificar agora diz que está na versão mais recente). Resultado: ______
- [ ] `ConsoleMode-Setup-x64.exe` por cima da beta: instala, abre como 1.7.0 e mantém todos os ajustes. Resultado: ______
- [ ] `ConsoleModeLegacy-Setup-x64.exe` por cima da 1.7.0: o instalador e a entrada em "Aplicativos instalados" dizem **Console Mode Legacy**; o app abre com o título "Console Mode Legacy", mostra o tutorial antigo uma vez, e telas, áudio, atalhos do controle e idioma estão como na 1.7.0. Ajustes mostra "1.7.0 Legacy" e não tem as linhas de atualização. Resultado: ______
- [ ] Na Legacy, com um aplicativo adicionado pelo **+** escolhido na 1.7.0: o iniciador mostrado é o Steam Big Picture. Uma sessão pela Legacy (TV, voltar ao PC) funciona como na 1.6.2. Resultado: ______
- [ ] Mudar um ajuste na Legacy (HDR, por exemplo), fechar, e instalar a 1.7.0 por cima: os aplicativos do **+**, os perfis por jogo, o estilo da abertura e o atalho da visão de tarefas estão como antes, o aplicativo escolhido continua escolhido e o HDR ficou como mudado na Legacy. Resultado: ______
- [ ] De volta à Legacy mais uma vez: o tutorial antigo não aparece de novo e a interface escolhida nela (Desktop ou Console) foi lembrada. Resultado: ______
- [ ] A Legacy portátil numa pasta própria abre com os ajustes padrão (dados na `ConsoleMode_Data` ao lado) e convive com a 1.7.0 instalada, uma aberta por vez. Resultado: ______
- [ ] Depois de publicar o rascunho: a tag `v1.7.0` aparece, a beta instalada oferece a 1.7.0 (nunca a Legacy) e o workflow **Winget** roda sozinho. Resultado: ______

## Interface única e tour guiado (1.7.0)

Pré-condições: um `config.json` sem `consoleTourDone` (vale para quem atualiza de uma versão anterior, mesmo tendo visto o tutorial antigo). Teste com controle, só com mouse e só com teclado.

### Uma interface só

- [ ] O app abre maximizado, direto na interface Console, com e sem controle conectado; não há mais o botão "Modo desktop" no topo nem a opção Interface em Sistema → App. Resultado: ______
- [ ] Restaurar a janela (botão do meio) deixa ela no tamanho antigo e tudo continua utilizável; maximizar volta. Resultado: ______
- [ ] Iniciado escondido (Iniciar com o Windows, `--start`, um controle conectando com o app na bandeja): a janela não aparece sozinha; ao abri-la pela bandeja, ela maximiza. Resultado: ______
- [ ] Só com mouse e teclado: clicar nas abas, Page Up / Page Down, setas, Enter e Esc navegam em tudo (Início, Sessão, Sistema, listas de opções, editor de atalhos). Resultado: ______
- [ ] Um `config.json` antigo com `"uiMode": "desktop"` abre normalmente na interface Console; a chave some na próxima gravação. Resultado: ______
- [ ] Sistema → Extras opcionais, contador de FPS: estilo, tamanho, posição, cor, cartão, itens do jogo e do PC e "uma linha" mudam o contador na sessão; sem RTSS a linha do estilo fica desabilitada, e tamanho/posição/cor só valem com um estilo que desenha, os itens só no estilo personalizado. Resultado: ______
- [ ] Sistema → Ao entrar no modo console, com Aplicativo personalizado: "Argumentos" e "Processo a acompanhar" aceitam texto (o teclado na tela não é necessário para o resto) e ficam salvos ao reabrir. Resultado: ______
- [ ] Sistema → Atalho, ajuda e dados: "Diagnóstico → Copiar relatório" põe o relatório na área de transferência e mostra o aviso; a versão do app aparece no fim da lista. Resultado: ______
- [ ] Sistema: com o foco numa linha, a descrição dela aparece embaixo da lista (até 3 linhas); no trilho das categorias, some. Em alemão, francês e russo o texto não estoura. Resultado: ______

- [ ] Aba Sessão: as telas aparecem como em Configurações → Sistema → Tela do Windows: na mesma posição relativa, na proporção real (um monitor girado aparece em pé) e com um espaço entre elas; uma tela desligada no Windows aparece tracejada à direita. Os textos encolhem para caber nas telas pequenas. Resultado: ______
- [ ] O direcional anda entre as telas pela posição delas no mapa (direita vai para a tela à direita etc.) e A abre o painel de papel da tela. Resultado: ______

### Abertura

- [ ] Ao abrir o app ("Liga o PC"): no escuro, a luz de energia da base acende e pulsa duas vezes, a base aparece, a tela se desenha e dá um clarão verde, o > e o _ são digitados (sem pontinhos antes), o cursor pisca três vezes e termina aceso, o nome aparece e toca o som de entrada; some com um fade em uns 3 s (ou quando o app termina de carregar, se demorar mais) e o Início aparece pronto (o tour, na primeira vez). Resultado: ______
- [ ] Um botão do controle, um clique ou uma tecla durante a abertura pula para a interface e não faz mais nada (não começa sessão, não troca de aba). Resultado: ______
- [ ] Sistema → App → "Estilo da abertura" → "Nenhuma (abre direto)": reabrir o app vai direto para a interface, sem som; "Som da abertura" e "Ver a abertura" ficam desabilitados. Escolher um estilo de novo religa a abertura. Com o som desligado: abertura muda; ligar o som toca o som. Uma config antiga com a abertura desligada aparece como "Nenhuma". Resultado: ______
- [ ] "Sons da interface" desligado não silencia a abertura (ela tem o próprio ajuste). Resultado: ______
- [ ] Sistema → App → "Estilo da abertura": Console Mode, "Inspirada no Xbox 360" (fundo claro, faixas verdes e prateadas girando em volta de um orbe que cresce num clarão, logo com o nome escuro) e "Inspirada no PS4" (azul, ondas de luz passando, partículas subindo, logo na luz), cada um com o seu som; a escolha fica salva e vale na próxima abertura do app. Resultado: ______
- [ ] Sem estilo escolhido (config sem `introStyle`): abrindo o app várias vezes, quase sempre vem a do Console Mode e de vez em quando (cerca de 1 em 8) a do Xbox 360 ou a do PS4, cada uma com o seu som. Escolher qualquer estilo em Sistema → App (até "Console Mode", já marcado) grava `introStyle` e, daí em diante, só vem aquele. Resultado: ______
- [ ] "Ver a abertura" toca o estilo escolhido na hora, por cima da interface, e some sozinha (ou com qualquer botão). Resultado: ______
- [ ] Iniciar com o Windows / `--start` / bandeja: nenhuma abertura nem som com a janela escondida. Com as animações do Windows desligadas, o logo aparece parado e some sem fade. Resultado: ______

### Atalho da visão de tarefas

- [ ] Numa instalação nova e numa que já existia, Sistema → Controle → **Atalho do controle para a visão de tarefas** já mostra Select + X. Noutra rodada, trocar para só o botão Xbox (com o atalho de abrir o Console Mode desligado). Fora da sessão e numa sessão, segurar o atalho abre a visão de tarefas do Windows. Resultado: ______
- [ ] Controle **Xbox**, com ela aberta: o próprio Windows move a seleção, cada toque anda **uma** casa só (sem repetir), **A** abre, **B** fecha; o atalho de novo também fecha. Com o controle como mouse ligado, o ponteiro não se mexe enquanto a visão está aberta. Resultado: ______
- [ ] Controle **PlayStation** (sem DS4Windows/Steam Input transformando em Xbox): direcional e analógico esquerdo movem a seleção (segurar repete), ✕ abre, ○ fecha. Fechando com o mouse, o controle volta ao jogo (✕ não vira Enter). Com **Navegar na visão de tarefas com controle PlayStation** desligado, o controle PlayStation não mexe na visão. Resultado: ______
- [ ] Com o menu da sessão aberto, o atalho fecha o menu e abre a visão de tarefas. Resultado: ______
- [ ] Nas três primeiras vezes, o aviso "Visão de tarefas" desliza no canto com os botões do controle em uso (A/B ou ✕/○) e a visão abre ~1,6 s depois; da quarta em diante abre na hora, sem aviso. O aviso não aparece como janela dentro da visão de tarefas. Resultado: ______

### Lista de Sistema e outros apps

- [ ] Aviso de início de sessão (com o atalho do menu definido) e de bateria fraca: entra deslizando da borda direita da TV, sem aparecer em outra tela ao lado; o fundo em volta do card é transparente (sem retângulo preto); a barrinha verde esvazia e o aviso sai deslizando para a direita. O jogo não perde o foco em nenhum momento. Resultado: ______

- [ ] Com o atalho configurado e o uso fora da sessão habilitado, testar a prévia na bandeja. Conferir o selo da prévia e a ausência do limite e do contador de FPS.
- [ ] Fora da sessão, **Controlar o mouse com o controle** move o ponteiro e clica; com a janela do Console Mode em primeiro plano o controle volta a navegar a interface (o mouse espera); com o menu aberto, também. **Ocultar o cursor** some com a seta. Começar uma sessão desliga os dois; fechar o Console Mode traz o cursor de volta. Resultado: ______
- [ ] Sistema → Controle → **Menu da sessão fora do modo console** desligado: o atalho não abre o menu fora da sessão (abre numa sessão), o ícone da bandeja continua abrindo; desligar com o mouse do controle ligado o desliga. Resultado: ______

- [ ] Escala de console: com o Windows em 100 %, 125 %, 150 % e 200 % (Configurações → Sistema → Tela → Escala), a Início, a Sessão, o Sistema e o Menu da sessão ocupam a mesma proporção da tela, sem nada cortado ou gigante. Na TV 4K, igual a uma TV 1080p. Com a janela restaurada e redimensionada, a interface encolhe junto, sem cortar. Resultado: ______

- [ ] Início: os ícones dos tiles (Steam, Playnite, Xbox e um app personalizado) têm bordas lisas, sem serrilhado, com o tile parado e com foco; repetir com a tela em 150 % de escala e arrastando a janela para uma tela de escala diferente. Resultado: ______

- [ ] Sistema, numa categoria longa (App, Extras opcionais): a borda de baixo esmaece no fundo enquanto há linhas abaixo, e a de cima quando já rolou; no fim e no começo da lista, a borda fica limpa. A barra fina à direita aparece só quando a lista rola e acompanha a posição (controle, roda do mouse e teclado). Ao entrar na aba Sistema e ao trocar de categoria (de uma curta, como Tela de jogo, para App), a borda de baixo já aparece esmaecida, sem mostrar a lista cortada por um instante. No menu da sessão, a lista do painel lateral faz o mesmo (com o "Fechar menu" fora da tela, a borda de baixo esmaece e a barra aparece). Resultado: ______
- [ ] Sistema → Outros apps do desenvolvedor: ControlFS (Alpha), Tako Launcher (Alpha fechado) e JoyChromium (Beta) em três cards lado a lado, com a arte em cima e nome, fase e descrição embaixo; o card com foco cresce sem ser cortado nas bordas, e esquerda/direita passam de um para outro; A abre a página do GitHub de cada um. Não há mais WakeOn nem Next Boost. Resultado: ______

### Vários aplicativos personalizados

- [ ] Início: depois dos lançadores aparece o bloco **+ Adicionar app**; A (ou clique) nele abre o seletor de arquivo; escolher um `.exe` cria um bloco com o ícone e o nome do programa (a descrição do exe), já selecionado. Passar o foco pelo "+" não troca o lançador. Resultado: ______
- [ ] Adicionar dois ou três apps: cada um tem o seu bloco; selecionar um mostra em Sistema → Ao entrar no modo console o .exe, os argumentos e o processo a acompanhar **dele**, e editar muda só ele (confira trocando de bloco e voltando). Resultado: ______
- [ ] "Remover este aplicativo" tira o bloco e o Steam Big Picture passa a abrir; os outros apps continuam. Reabrir o app mantém a lista, o selecionado e os campos de cada um. Resultado: ______
- [ ] Config antiga com um app personalizado: ele aparece como o primeiro bloco, selecionado se era o lançador. Resultado: ______
- [ ] Sessão com um app que é só um iniciador (abre outro programa e fecha), com "Processo a acompanhar" vazio: o log mostra "X abriu Y e fechou; a sessão passa a acompanhar Y", a janela de Y vai para a tela de jogo e a sessão termina uns 8 s depois que Y fecha. Com "Processo a acompanhar" preenchido, vale o processo escrito. Resultado: ______

### Tour guiado

- [ ] Primeira abertura: o tour abre sozinho em "Bem-vindo ao Console Mode", 1 de 9, com o cartão no meio da tela e o fundo escurecido. Resultado: ______
- [ ] Cada parada troca para a aba certa e o recorte (com contorno na cor de destaque) envolve: as abas; a fileira de iniciadores; Jogar agora e o botão redondo; as telas (Sessão); os ajustes rápidos (Sessão, rolando se precisar); as categorias (Sistema); as três linhas de atalho (Sistema → Controle). Resultado: ______
- [ ] O cartão nunca cobre o recorte nem sai da tela: em 1080p, em 4K com escala de 150% e com a janela restaurada (pequena). Redimensionar com o tour aberto reposiciona recorte e cartão. Resultado: ______
- [ ] Controle: A avança, B pula, as setas andam entre Próximo / Voltar / Pular; LB/RB, Start e Y não fazem nada durante o tour (nenhuma sessão começa). Mouse: os três botões funcionam e clicar no fundo escuro não faz nada. Teclado: Enter avança, Esc pula. Resultado: ______
- [ ] Os símbolos nos textos seguem o controle: LB/RB, A, ☰ e Y no Xbox; L1/R1, ✕, OPTIONS e △ no PlayStation (e mudam se trocar o layout em Sistema → Controle). Resultado: ______
- [ ] "Começar" (última parada) ou "Pular tutorial" volta para o Início com o foco em Jogar agora e grava `consoleTourDone: true` (e `shortcutsOnboardingDone`); reabrir o app não mostra o tour de novo. Resultado: ______
- [ ] Sistema → App → Tutorial abre o tour de novo, do começo. Resultado: ______
- [ ] O app iniciado escondido mostra o tour só quando a janela é aberta pela bandeja; com uma sessão ativa, nunca. Resultado: ______
- [ ] Alemão, francês e russo: título e texto do cartão quebram linha sem cortar; os botões cabem. Resultado: ______


## Samsung Tizen — descoberta, pareamento e entrada HDMI

A integração foi conferida no protocolo local de uma Q77D; isso não comprova todos os modelos Tizen nem o início completo de uma sessão. Os itens manuais abaixo continuam pendentes até serem executados no equipamento correspondente.

### Verificações automatizadas

- [ ] Executar `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj`: validar formato e rejeição de MAC, escolha entre TVs, limites da busca local, leitura EDID, sequência de energia/HDMI e estado necessário da tela de jogo. Resultado: ______
- [ ] Confirmar nos testes simulados HTTP que `Accept: application/json` está presente, ids correspondentes em número ou texto e respostas sem id são aceitos; resposta inválida, id divergente, erro HTTP ou falta de confirmação nunca viram sucesso. Resultado: ______
- [ ] Confirmar nos testes simulados que HDMI memorizado em espera não dispensa o comando explícito `powerOn` nem a leitura posterior de energia; cancelamento ou recusa bloqueiam os comandos de entrada. Nenhum comando de alternar energia ou desligar é enviado. Resultado: ______
- [ ] Compilar a aplicação no Windows; testes de lógica não substituem os itens de TV, vídeo e rede abaixo. Resultado: ______

### Verificações manuais no equipamento

Pré-condições: TV ligada para a primeira busca e autorização, PC e TV na mesma rede local, **Ligar com dispositivo móvel** e **IP Remote** ativos em Todas as configurações → Conexão → Rede → Configurações avançadas. Registrar modelo e firmware usados, sem publicar dados pessoais da rede.

- [ ] Selecionar **Samsung Tizen (rede)** e buscar com os campos vazios: encontrar a TV, mostrar nome/modelo/IP e salvar IP e MAC ativo; nenhuma autorização é pedida só para buscar. Com MAC ausente, **Testar a TV** e iniciar sessão também buscam a TV. Resultado: ______
- [ ] Ethernet e Wi-Fi: comparar o MAC descoberto com o da conexão ativa nas configurações da TV. Não usar o MAC da interface inativa nem do roteador. Sem MAC disponível, mostrar orientação e não declarar configuração completa. Resultado: ______
- [ ] Duas TVs Samsung: sem configuração anterior, exigir seleção. Após DHCP alterar o IP, nova busca acompanha o MAC salvo; sem a TV conhecida, não substituí-la silenciosamente por outra. Resultado: ______
- [ ] TV indisponível, rede isolada ou firewall bloqueando: preservar os endereços salvos e orientar ligar/conectar a TV. Multicast bloqueado: testar a busca limitada à faixa IPv4 local /24; em sub-rede maior, testar descoberta SSDP fora dessa faixa. Resultado: ______
- [ ] Alterar manualmente IP/MAC ou trocar provedor durante a busca: resultado atrasado não substitui a edição. A busca termina dentro do limite e a interface continua utilizável. Reiniciar e trocar idioma preservam os dados e os textos corretos. Resultado: ______
- [ ] Selecionar a Samsung conectada como tela de jogo e comparar a porta detectada com o cabo físico. Mover entre HDMI 1–4, atualizar as telas e conferir a nova porta, inclusive após alteração de nomes DISPLAYn. Resultado: ______
- [ ] EDID ausente, conexão via receiver/adaptador, tela não Samsung ou tela removida: não adivinhar porta nem enviar seleção de entrada. Sem IP e com MAC válido: enviar apenas Wake-on-LAN e informar somente envio, sem afirmar resposta da TV. Resultado: ______
- [ ] Usar **Testar a TV**, aceitar a autorização no controle e confirmar energia/HDMI na TV. Reabrir o aplicativo: reutilizar o pareamento protegido. Copiar para outro usuário/PC ou revogar o acesso: orientar novo pareamento, sem expor o token em config.json ou logs. Resultado: ______
- [ ] Parear, desligar pelo controle e iniciar com um HDMI memorizado. Confirmar que o painel liga, que o app aguarda a leitura real de `powerOn` e só então confirma HDMI e altera as telas. Repetir logo após desligar e após pelo menos 15 minutos, com Ethernet e Wi-Fi se disponíveis. Resultado: ______
- [ ] TV já ligada: iniciar sessão não desliga nem alterna a energia. Com entrada já correta, não trocar para outro HDMI. Com outra entrada selecionada, confirmar a mudança para o HDMI detectado. Resultado: ______
- [ ] Demora de inicialização: a aceitação do comando de ligar sozinha não libera o launcher. Sem confirmação de energia no limite, IP Remote desativado, IP incorreto, acesso recusado ou firmware sem comandos necessários: mostrar erro e manter os monitores disponíveis. Resultado: ______
- [ ] TV marcada ativa pelo CCD, mas sem modo atual ou área de trabalho: não esconder os outros monitores nem abrir o launcher. Se a TV perder o modo após desligar os monitores ou aplicar 4K/120 Hz, restaurar a mesa e mostrar erro. Resultado: ______
- [ ] Com a TV pronta, verificar início e retorno completo com Steam Big Picture, Playnite e Xbox, incluindo resolução, HDR, áudio e monitores. Restaurar a mesa não desliga a Samsung, mesmo com opções Android antigas salvas. Resultado: ______
- [ ] Samsung selecionada: não exibir seletor manual HDMI, comandos ADB ou opção de desligar. Verificar descrição de compatibilidade e ajuda nos seis idiomas; não prometer suporte a todos os modelos Tizen. Resultado: ______

## Assistente inicial, polonês e distribuição autossuficiente

- [ ] Perfil novo e janela interativa: aguardar a abertura, mostrar o assistente uma vez, buscar TV sem pedir IP/MAC e permitir escolher explicitamente entre várias TVs. Pular conclui sem aplicar o rascunho; Cancelar permite retomar ao abrir de novo. Resultado: ______
- [ ] Voltar/Avançar preservam TV, tela, modo e iniciador; Concluir grava todos juntos. Cancelar enquanto busca ou pareia encerra a espera, sem iniciar uma sessão nem alterar as telas. Falha ao salvar deixa o assistente disponível para nova tentativa. Resultado: ______
- [ ] Escolher a Samsung física, modo disponível (inclusive 4K/120 Hz quando anunciado), launcher e opção de esconder outras telas. Testar a TV confirma energia/HDMI sem desligar monitores; somente iniciar a sessão aplica os modos. Resultado: ______
- [ ] Reabrir em Sistema → App → Configuração inicial preserva a escolha atual. Bandeja/`--start` não abrem assistente escondido; abrir a janela depois oferece o assistente pendente. Um segundo pedido para mostrar a janela durante a abertura não cria dois diálogos. Resultado: ______
- [ ] Windows/instalador em polonês escolhem Polski automaticamente; a escolha salva prevalece. Conferir os sete idiomas, caracteres poloneses, dicas, status, erros e botões sem recorte. Resultado: ______
- [ ] Com TV pareada, alterar seu IP no DHCP e iniciar sem editar campos: localizar a mesma identidade, salvar o IP novo e reutilizar o pareamento. Reabrir o app e confirmar a persistência; se o teste HDMI falhar depois da descoberta, ainda manter o IP recuperado. Resultado: ______
- [ ] IP antigo ocupado por outra Samsung: não enviar o token para ela. TV conhecida ausente ou duas respostas com a mesma identidade: não escolher outro aparelho. Trocar provedor/editar os campos durante o teste não permite que o resultado antigo sobrescreva a edição. Resultado: ______
- [ ] Migrar um token antigo associado ao IP para a identidade estável, revogar acesso na TV e tentar novamente: não reimportar uma cópia antiga inválida; solicitar novo pareamento. Conferir que config e logs não contêm o token. Resultado: ______
- [ ] Em Windows 10/11 x64 limpo, sem .NET/Windows App SDK previamente instalados, executar apenas `ConsoleMode-Portable-x64.exe`: abrir a interface e extrair os componentes incluídos. Os dados ficam em `ConsoleMode_Data` ao lado do EXE. Resultado: ______
- [ ] Executar `ConsoleMode-Setup-x64.exe` por usuário sem privilégios de administrador; selecionar polonês, conferir atalhos e idioma, instalar/atualizar, abrir e desinstalar. O atualizador consulta SENTII1337/consolemode, preservando as mudanças Samsung. Resultado: ______


## Menu nativo na TV e ação do botão PS / Xbox

Os testes físicos abaixo estão pendentes. Os testes de política e a compilação não comprovam a captura do botão em cada controle nem a posição real da janela na TV.

- [ ] Configurar o botão PS / Xbox como atalho de abrir; Ação do botão Home = Abrir menu do Console Mode, toque curto ativo. Com a sessão inativa e o app na bandeja, um toque mostra o menu principal no PC sem ligar a TV, esconder monitores ou abrir a Steam. Resultado: ______
- [ ] Escolher Iniciar sessão do console na ação do botão Home: manter a alternativa de iniciar a sessão configurada. Desativar toque curto exige segurar; repetir após reiniciar e conferir os sete idiomas. Resultado: ______
- [ ] Steam aberta: com Guide button focuses Steam desativado em Steam → Configurações → Controle, o botão chega ao Console Mode. Testar Xbox, DualSense e DualShock com cabo/Bluetooth conforme disponíveis; anotar captura, repetição e conflitos com Game Bar/Steam Input. Resultado: ______
- [ ] Selecionar Menu do Console Mode e Jogar agora: acordar/confirmar a Samsung, aplicar HDMI/telas e mostrar a interface nativa em tela cheia na TV. Nenhum iniciador externo abre automaticamente. Repetir com a TV já ligada e em espera. Resultado: ______
- [ ] No menu nativo, apenas mudar o foco ou selecionar um tile não abre o programa. Abrir iniciador selecionado abre a escolha na TV; recusar escolha inválida ou novo pedido fora do estado de menu pronto. Resultado: ______
- [ ] Abrir Steam Big Picture pelo menu nativo, fechar Big Picture e voltar ao menu na TV com a sessão ainda ativa. Repetir com Playnite e app personalizado/processo acompanhado; fechar só um jogo não encerra a Steam nem a sessão indevidamente. Resultado: ______
- [ ] Durante a sessão na TV, PS / Xbox com ação de mostrar menu traz o menu para a TV sem restaurar o desktop nem iniciar uma segunda sessão. Resultado: ______
- [ ] Voltar ao PC pelo menu, atalho configurado e bandeja: restaurar monitores, modo, HDR, áudio e posição/tamanho/estado anterior da janela nativa. Sair do Console Mode também restaura antes de fechar. Resultado: ______
- [ ] Selecionar Steam/Playnite/app personalizado diretamente e Jogar agora: manter o fluxo anterior, restaurando a mesa ao fechar o iniciador/processo correspondente. Resultado: ______


### Menu PS / Xbox em tela cheia no PC

- [ ] Com a ação de mostrar menu e o atalho configurados, pressionar PS / Xbox a partir da janela normal/restaurada, minimizada e oculta na bandeja: sempre abrir a Home em tela cheia no monitor do PC, sem iniciar a sessão na TV. Resultado: ______
- [ ] A partir dessa Home em tela cheia no PC, iniciar a sessão com menu na TV e depois Voltar ao PC: restaurar os monitores e preservar o estado de tela cheia que a janela tinha no PC. Resultado: ______


### HDMI Samsung ainda inicializando após o despertar

Os testes físicos completos abaixo estão pendentes. Uma verificação local do protocolo em Q77D confirmou a sequência fonte TV → espera → ligar → HDMI 3 por nova leitura; isso não comprova o início completo com monitores, menu, áudio e controle. Uma resposta de energia ligada ou a aceitação do comando de entrada não substitui a confirmação posterior do HDMI correto.

- [ ] TV pareada em espera, imediatamente após desligar e após espera longa: iniciar a sessão, observar o painel ligar e aguardar a entrada detectada no EDID. Conferir que as telas do Windows só são alteradas depois da confirmação do HDMI. Resultado: ______
- [ ] Antes de desligar, deixar a TV em outro HDMI, canal de TV ou aplicativo interno: ao iniciar a sessão, selecionar a entrada física do PC, sem alternar entradas por tentativa. Resultado: ______
- [ ] Mesmo com a TV já ligada e informando o HDMI correto, enviar explicitamente a entrada detectada e conferir por nova leitura; o comando deve ser idempotente, sem alternar para outra fonte. Com outra entrada selecionada, confirmar a mudança antes de liberar o menu/launcher. Resultado: ______
- [ ] Nos testes simulados HTTP, confirmar a sequência após `powerOn`: comando explícito da entrada detectada, seguido de nova leitura; não consultar a fonte memorizada para pular o comando. Perda/reset de conexão no envio ou na confirmação não permite anunciar sucesso sem leitura posterior correspondente. Resultado: ______
- [ ] Nos testes simulados, provocar conexão temporariamente indisponível e erro transitório de estado no comando/leitura HDMI: repetir dentro do limite de 15 segundos, sem manter a interface bloqueada indefinidamente. Ao exceder o limite ou nunca confirmar a entrada, não anunciar sucesso nem alterar os monitores. Resultado: ______
- [ ] Token expirado, acesso recusado ou resposta malformada: falhar imediatamente sem repetir como se fosse inicialização temporária. Orientar nova autorização quando necessário, mantendo a mesa disponível e sem expor o token no log. Resultado: ______


### Foco do controle após abrir o menu com PS / Xbox

Os testes físicos completos abaixo estão pendentes; não substituir por teste de lógica ou compilação.

- [ ] Com Steam ou outra janela em primeiro plano, pressionar PS / Xbox com a ação de mostrar menu: abrir Console Mode em tela cheia e navegar imediatamente pelo direcional/analógico e confirmar com A/✕, sem clicar com o mouse. Repetir com a janela minimizada, na bandeja e já na Home. Resultado: ______
- [ ] Em uma sessão nativa na TV, abrir o menu pelo PS / Xbox e conferir a mesma navegação imediata e confirmação com A/✕, inclusive ao voltar de um iniciador. Resultado: ______
- [ ] Tirar o Console Mode do primeiro plano e pressionar direcional/A/✕: não operar a interface oculta ao fundo. Os atalhos globais configurados continuam seguindo sua própria ação. Voltar ao menu e manter o foco em um controle válido. Resultado: ______
- [ ] Abrir o iniciador escolhido: ele fica à frente do menu; Console Mode não permanece como janela sempre no topo cobrindo Steam, Playnite ou o app. Ao fechar o iniciador, o menu volta a receber controle sem uso do mouse. Resultado: ______


### Confirmação da tela de jogo com controle

Os testes físicos abaixo estão pendentes. Usar uma configuração de tela/modo ainda não confirmada, a TV como tela de jogo e controles Xbox e PlayStation; no Sony, testar a leitura HID direta sem remapeamento para Xbox.

- [ ] Iniciar a sessão pela primeira vez com essa configuração: a pergunta aparece na TV, em primeiro plano, com os dois botões e a contagem visíveis, inclusive com a escala usada na TV. A contagem começa depois de a interface carregar. Resultado: ______
- [ ] No PlayStation, soltar o botão usado para iniciar e pressionar ✕ novamente: aceitar a configuração sem mouse. Repetir com A no Xbox. Conferir os símbolos do controle detectado e repetir por USB/Bluetooth quando disponíveis. Resultado: ______
- [ ] Em novas tentativas, pressionar ○ no PlayStation, B no Xbox ou Esc no teclado: desfazer a tentativa e restaurar a mesa, sem abrir o iniciador nem salvar a configuração como confirmada. Resultado: ______
- [ ] Mover o direcional e os analógicos e pressionar outros botões, como □/△ ou X/Y do Xbox e os ombros: não aceitar nem rejeitar a configuração; a pergunta continua aberta até uma decisão explícita ou o fim do tempo. Resultado: ______
- [ ] Iniciar mantendo ✕/A pressionado até a pergunta aparecer: não aceitar automaticamente. Só confirmar depois de soltar e pressionar o botão novamente. Resultado: ______
- [ ] Abrir a pergunta com outra janela antes em primeiro plano: ela recebe o foco, com Sim, continuar como botão padrão. Enter/Espaço, Esc e os dois botões pelo mouse funcionam; ao tirar a pergunta do primeiro plano, o controle não a responde ao fundo. Resultado: ______
- [ ] Deixar os 15 segundos terminarem e, em outra tentativa, fechar a pergunta pelo X: restaurar os monitores e demais ajustes da mesa, sem iniciar o launcher ou marcar a configuração como confirmada. Resultado: ______
- [ ] Confirmar uma configuração, voltar ao PC e iniciar novamente sem mudar tela/modo: não repetir a pergunta. Trocar para uma configuração ainda não confirmada volta a exigir confirmação. Resultado: ______
- [ ] Abrir Confirmação na TV pelos ajustes: repetir confirmação, recusa, navegação sem decisão, botão mantido, teclado/mouse e tempo esgotado; conferir o resultado e a origem da resposta. Esse teste não altera as telas nem substitui a confirmação da primeira sessão real. Resultado: ______

### RDR2, Big Picture e DualSense no Windows 11

Provas físicas pendentes. Registrar o modelo, a conexão, a versão do driver, o estado do Steam Input e o modo que o Windows realmente aplicou. Guardar os arquivos de teste e o estado inicial dos monitores antes de iniciar.

- [ ] Usar Samsung 3840 × 2160 a 120 Hz e dois monitores de mesa. Desativar os dois monitores na sessão e confirmar o modo real. Repetir com outra tela, 2560 × 1440 a 75 Hz e uma frequência fracionária oferecida pelo driver. Verificar a saída do jogo além da resolução do Windows.
- [ ] Atualizar um perfil com `rdr2DisplaySyncEnabled` em `false` e outro em `true`. Verificar a ausência da opção nos ajustes e no tour e a preservação das demais preferências. Confirmar que iniciar o aplicativo não aciona o teste da TV.
- [ ] Com RDR2 fechado, iniciar Big Picture e abrir o jogo pela biblioteca, sem seleção prévia no Console Mode. Antes do inicializador, verificar a cópia e o tamanho e a frequência em `system.xml`. Confirmar que o modo de janela, a API, a qualidade, os índices de saída e os campos desconhecidos não mudaram. Repetir com um perfil de jogo diferente e conferir o modo de entrada no log.
- [ ] Repetir com valores já iguais e comparar data e hash do arquivo. Repetir com o jogo aberto, arquivo ausente, XML inválido ou pasta sem permissão de gravação. Confirmar o registro do motivo e a abertura do Steam ou de outra aplicação sem alerta bloqueante e sem criar um XML.
- [ ] Testar retorno normal, cancelamento e interrupção após preparar o vídeo. Alterar uma opção gráfica e uma dimensão durante a partida. Restaurar apenas os campos que ainda correspondem aos aplicados. Conferir os dois monitores, a tela principal, HDR, resolução, áudio e ausência de alterações de topologia ao abrir ou fechar o painel.
- [ ] Voltar ao PC com RDR2 aberto, reiniciar o Console Mode e tentar iniciar nova sessão. Conferir que a cópia pendente é preservada. Fechar o jogo e confirmar a restauração mesmo sem o diário dos monitores.
- [ ] Testar **USB** e **Bluetooth** com Steam fechado, com Big Picture e com o jogo da biblioteca. Repetir com Steam Input ligado e desligado e em janela sem bordas e tela cheia exclusiva. Anotar se o Steam ou o jogo também reage ao atalho, ao direcional, a ✕ e a ○. Não pressupor pausa automática.
- [ ] Em **Testar controle**, apertar Create sozinho e depois Create + △. Registrar por fonte o ID e o comprimento do relatório, **0x0020** e **0x8020**. Comparar HID nativo e XInput virtual. Se XInput ficar em **0x8000** enquanto HID chega a **0x8020**, conferir a captura e a execução pelo HID. Se o HID também omitir Create, anotar o relatório, testar por cabo e escolher outra combinação.
- [ ] Iniciar com `CONSOLEMODE_CONTROLLER_TRACE=1` para registrar as transições na captura e no jogo. Conferir `0x01` USB, `0x01` básico Bluetooth com ou sem preenchimento e `0x31` estendido quando disponíveis. Identificar a etapa que recusou a ação e conferir que o log não contém pacotes brutos ou caminhos HID.
- [ ] Testar Create antes e depois de △, liberação antes de 1 s, retenção por 5 s, liberação parcial, repetição, dois controles com um botão em cada um, desconexão no meio, reconexão com botões pressionados e retorno da suspensão. Exigir uma ação por gesto completo em um único controle.
- [ ] Conferir Create sozinho, Options, PS, clique do touchpad, **Create + □** e **Options + Create**. No perfil padrão, PS / Guide fica com o Steam. Com Home configurado explicitamente, confirmar o aviso sobre **Guide button focuses Steam**. Se a sobreposição identificável do Steam estiver em primeiro plano, não abrir um segundo painel.
- [ ] Abrir o painel sobre RDR2, ajustar o volume e voltar à partida sem passar pela área de trabalho. Repetir após a recriação da janela e após fechar o jogo com o painel aberto. Outro jogo em primeiro plano deve ter prioridade sobre RDR2 em segundo plano. Verificar o comportamento com o launcher da Rockstar na frente.

### Script UAC separado (somente máquina virtual)

Estes testes estão pendentes. Não alterar o UAC do PC do usuário para validar o script nem automatizar o aceite da janela de segurança.

- [ ] Em uma VM Windows descartável, abrir Toggle-UAC.bat: mostrar menu e mensagens em inglês, solicitar elevação padrão quando necessário e sair sem alterar nada ao escolher Exit ou cancelar a elevação. Resultado: ______
- [ ] Na VM, escolher Disable UAC e Enable UAC em tentativas separadas: alterar apenas EnableLUA para 0 e 1, conferir o resultado, informar reinício manual e mostrar erro se a gravação falhar. Reiniciar manualmente entre os cenários e verificar o estado efetivo. Resultado: ______
- [ ] Instalar/atualizar Console Mode sem selecionar os novos ajustes opcionais e iniciar/restaurar uma sessão: não executar o script UAC separado nem o helper de ajustes do Windows. Outras políticas, o Defender e a área de trabalho segura continuam como estavam. Resultado: ______

### Notificações do Windows durante a sessão na TV

Os testes físicos abaixo estão pendentes. O perfil silencioso do Windows é independente da confirmação do HDMI e da sessão de foco com temporizador. Alarmes e exceções gerenciadas pelo Windows podem continuar aparecendo; não anunciar bloqueio de todo tipo de aviso.

- [ ] Configuração sem a nova chave: a opção Silenciar notificações ao jogar vem ligada em Sistema. Desligar, salvar e reabrir o app conserva a escolha; desligada, iniciar e encerrar a sessão sem alterar o perfil de notificações. Resultado: ______
- [ ] Com notificações livres no PC, iniciar uma sessão válida na TV: ativar o perfil silencioso somente depois de preparar/confirmar a tela e antes de abrir o iniciador. Voltar ao PC restaura o perfil livre original e remove a cópia de recuperação somente após confirmar a restauração. Resultado: ______
- [ ] Antes de iniciar, selecionar Somente alarmes no Windows: manter esse perfil durante e depois da sessão, sem criar uma restauração para desligá-lo. Repetir com Somente prioridade e confirmar a restauração exata desse perfil ao voltar ao PC. Resultado: ______
- [ ] Falhar na preparação da TV, recusar a confirmação ou deixar seu tempo acabar: não ativar o perfil silencioso. Provocar falha do iniciador depois de ativá-lo: a restauração de segurança também devolve o perfil anterior. Resultado: ______
- [ ] Durante a sessão, escolher manualmente um perfil diferente no Windows: ao voltar ao PC, preservar essa escolha. Não substituir silenciosamente esse perfil pela cópia anterior. Resultado: ______
- [ ] Interromper o app depois de gravar a cópia e depois de ativar o perfil silencioso, inclusive quando o diário normal das telas já tiver sido removido: na próxima abertura, recuperar o perfil anterior pela cópia independente. Cópia inválida ou falha da interface do Windows mantém os dados recuperáveis e informa o problema. Resultado: ______
- [ ] Em uma versão do Windows sem suporte ao controle do perfil, ou simulando falha de leitura/gravação: a sessão na TV continua e mostra aviso traduzido; não anunciar que as notificações foram silenciadas. Falha de restauração exige aviso claro e conserva a cópia para nova tentativa. Resultado: ______

### Ajustes opcionais do Windows no instalador

Os testes que alteram o UAC devem ser feitos somente em uma VM Windows descartável e estão pendentes. No PC do usuário, validar a instalação padrão e os testes simulados sem alterar o UAC. A autorização do Windows é manual; não automatizar o aceite da janela de segurança.

- [ ] Instalação interativa nova, nos sete idiomas: mostrar separadamente Ocultar perguntas de acesso à rede e Desativar UAC, ambas desmarcadas, com indicação de permissão de administrador e do efeito/reinício do UAC. Sem selecionar nenhuma, concluir a instalação por usuário sem executar o helper elevado. Resultado: ______
- [ ] Na VM, selecionar uma ou ambas as opções e reinstalar depois: solicitar somente uma autorização de administrador por execução selecionada e não marcar novamente os ajustes por causa da seleção anterior. Iniciar Console Mode como o usuário original, sem herdar a elevação do helper. Resultado: ______
- [ ] Executar atualização silenciosa, inclusive com nomes dessas tarefas em `/TASKS`: ignorar os ajustes opcionais e não iniciar helper nem pedir elevação. Conferir os valores anteriores e a instalação/abertura normal do app. Resultado: ______
- [ ] Selecionar somente perguntas de rede: mudar apenas NotifyOnListen dos perfis Private/Public. A proteção, regras, ações padrão e perfil Domain continuam iguais; ocultar perguntas não concede acesso de rede aos jogos. Resultado: ______
- [ ] Na VM, selecionar somente UAC: escrever apenas EnableLUA=0 na visão de registro de 64 bits, confirmar por leitura e informar reinício manual somente quando o valor tiver mudado. Conservar as outras políticas do UAC; não reiniciar automaticamente nem executar esse ajuste no início de uma sessão de jogo. Resultado: ______
- [ ] Cancelar a autorização de administrador: o app continua instalado e o resultado informa o cancelamento sem anunciar ajustes aplicados. Simular erro, política que anula o resultado, helper ausente/alterado ou tempo limite: mostrar falha e registrar o estado confirmado. Resultado: ______
- [ ] Selecionar ambas e provocar falha em uma operação depois da outra: informar quais ajustes foram realmente aplicados. Se o UAC mudou, avisar do reinício manual mesmo quando outra operação falhar; não anunciar êxito completo nem repetir ajustes silenciosamente. Resultado: ______
- [ ] Desinstalar Console Mode depois de selecionar os ajustes na VM: não reverter automaticamente as opções globais do Windows escolhidas pelo usuário. O script Toggle-UAC.bat continua sendo uma ferramenta manual separada. Resultado: ______

### RDR2 com dimensões de janela ausentes

- [ ] Usar cópias de teste sem `screenWidthWindowed`, sem `screenHeightWindowed` e sem ambos. Confirmar que a preparação não cria campos ausentes e que o jogo usa o modo adequado.
- [ ] Voltar ao PC e confirmar que os campos ausentes continuam ausentes e as alterações gráficas do jogador foram mantidas.

### Atalhos na tela inicial

- [ ] Conferir os quatro atalhos da tela inicial com os valores salvos, incluindo Não configurado. Alterar/remover um atalho e trocar o layout Xbox/PlayStation: atualizar a combinação imediatamente. Abrir a edição de cada cartão com o controle e voltar. Verificar legibilidade em 720p, 1080p e TV 4K com escala do Windows. Resultado: ______

- [x] Prévia local em polonês, janela de 946 × 754 pixels: nomes e combinações visíveis nos quatro cartões; nomes e descrições expostos na árvore de acessibilidade. Menu da sessão e Visão de tarefas abrem seus editores, Escape devolve o foco ao cartão, seta direita navega e Enter abre a edição. Verificado com mouse e teclado em 10/12/2026; teste físico do controle e TV continua pendente.

### Início e validação antes da sessão

- [ ] Em 1080p a 100% e 125% e em 4K a 150% e 200%, verificar **Jogar agora** e **…** lado a lado nos sete idiomas, sem coluna ou foco vazio. Verificar ida e volta pelo teclado, direcional, analógico, Tab e Shift+Tab. Conferir que **…** abre a aba de sessão.
- [ ] Com TV desconectada ou modo indisponível, verificar a indicação do problema antes do inicializador e a volta à mesa pela bandeja ou pelo atalho de emergência quando registrado. Executar o teste da conexão da TV apenas por solicitação em **Sistema → TV**.
- [x] Em 18/12/2026, 28 combinações de idioma e dimensão simulada em janelas WinUI ocultas passaram na medição e na navegação programática para os dois lados. O ensaio não inclui botões físicos nem troca real de DPI.
- [x] Histórico da versão anterior à remoção do botão. Prévia local em polonês, 10/12/2026: botão visível, relatório mostra SAMSUNG inativa no Windows e modo escolhido sem alterações, valida o arquivo RDR2 real e fecha com Escape devolvendo foco ao botão. SHA-256 de system.xml idêntico antes/depois. Teste físico do pad e cenários de erro continuam pendentes.

### Manifests do portátil e instalador

- [x] Reproduzida a falha de ativação WinUI 0x80040111 ao executar o portátil construído após o build normal; manifest embutido sem redirecionamento. Após isolar os diretórios intermediários, o portátil abre e responde à API local com versão 1.7.2-samsung.8, sessão inativa. Verificado em 10/12/2026.
- [ ] Gerar All após uma compilação normal e repetir All. A validação deve confirmar redirecionamento no portátil e ausência dele na pasta do instalador; executar ambos e verificar que continuam abrindo. Resultado: ______

### Entrega local samsung.8 — 10/12/2026

- [x] Publicação All concluiu com validação dos manifests embutidos: portátil redireciona WinUI ao diretório extraído; pasta do instalador usa DLLs locais.
- [x] EXE portátil final respondeu à API com versão 1.7.2-samsung.8 e sessão inativa. Dados temporários do teste foram retirados da pasta de entrega.
- [x] Atualização silenciosa da instalação existente terminou com código 0 e iniciou samsung.8. Valores de configuração do usuário preservados; EnableLUA e os estados de proteção/notificação dos perfis Private/Public conferidos antes/depois. Helper de ajustes do Windows ausente do log da atualização.
- [x] Histórico da versão anterior à remoção do botão. Interface instalada conferida com configuração real: cartões de atalhos legíveis e relatório mostrando modo escolhido 3840 × 2160 @ 120 Hz, HDMI 3 detectado e arquivo RDR2 válido. Escape fecha o relatório. Sem iniciar sessão na TV.
- [x] SHA256SUMS.txt corresponde aos dois EXEs entregues. 938 testes da aplicação e 12 testes simulados do helper aprovados.

Os cenários físicos de controle/TV e as validações UAC em VM continuam na checklist manual. Esta entrega verifica instalação, inicialização, interface e lógica automatizada.

## Otimização da leitura, cache de telas e inicialização

Verificação local do pacote samsung.9 (código `18fbb25`, Windows x64):

- [x] 944 testes de unidade e 12 testes do helper com gravações simuladas; build Windows sem avisos nem erros.
- [x] Manifestos WinUI verificados nos dois pacotes; portátil iniciado e instalação samsung.8 atualizada para samsung.9 com sessão inativa.
- [x] Portátil com capas e `--tray`: zero consultas PowerShell filhas, zero carregamentos de fundo e nenhum diagnóstico de controles antes de mostrar a janela.
- [x] Mostrar a janela carregou 48 capas; entrar em Sistema → Controle iniciou uma consulta e saiu de "verificando". Nenhuma permissão de despertar foi alterada.
- [x] Hash da configuração, UAC e proteção/notificações dos perfis de firewall preservados; helper opcional não executado e reinício não solicitado.
- [x] Cache de modos manteve a data de gravação da versão anterior durante duas inicializações da samsung.9.

Roteiro para repetir a verificação e completar os casos físicos; detalhes dos métodos em [PERFORMANCE.md](PERFORMANCE.md).

- [ ] Iniciar com `--tray`: nenhuma consulta PowerShell de despertar nem carregamento de capas antes de mostrar a janela. Resultado: ______
- [ ] Abrir a janela: fundo configurado aparece; trocar rapidamente capas/imagem/gradiente não mostra resultado antigo. Resultado: ______
- [ ] Abrir Sistema → Controle: estado de despertar é atualizado; abrir repetidamente durante a consulta não inicia consultas simultâneas. Resultado: ______
- [ ] Ativar despertar e conferir a nova consulta após a conclusão. Resultado: ______
- [ ] Com dois controles iguais, testar atalhos sem combinar botões de controles diferentes; desconectar e reconectar sem ações presas. Resultado: ______
- [ ] Confirmar navegação inicial neutra, repetição do direcional e duração dos atalhos, com PS/Xbox e HID. Resultado: ______
- [ ] Usar mouse pelo controle: movimento, rolagem, clique curto/longo e pausa ao abrir menu; desativar/reativar sem clique preso. Resultado: ______
- [ ] Atualizar telas e comparar lista de resoluções/Hz, incluindo TV inativa e modos persistidos; cache inalterado não deve ganhar nova data de gravação. Resultado: ______
- [ ] Alternar PC → TV → PC, mudar HDR e reconectar HDMI; atualizar deve descartar modos antigos e conservar restauração. Resultado: ______
- [ ] Comparar versões com `build/Measure-ConsoleMode.ps1`: três amostras de 10 s em bandeja, menu, jogo em foco e mouse pelo controle; usar o mesmo controle e configuração. Resultado: ______
- [ ] Medir abertura do menu separadamente (primeira abertura e posteriores); registrar CPU por um núcleo, memória privada, alocações e chamadas nativas com profiler quando disponível. Resultado: ______
- [ ] Validar instalador e portátil, conferir manifesto WinUI embutido, iniciar ambos e atualizar instalação com sessão inativa sem alterar configuração, UAC ou firewall. Resultado: ______

## Instalação opcional do RTSS

- [ ] Em uma máquina de teste sem RTSS, abra Sistema → Extras opcionais pelo controle. Cancele a confirmação e verifique que o WinGet não foi iniciado.
- [ ] Confirme a instalação. Verifique a caixa do instalador, o UAC e o bloqueio de cliques repetidos. Ao terminar, confira a versão, o contador e o limite sem reiniciar o Console Mode.
- [ ] Teste sem WinGet, sem rede e com o instalador cancelado. A página do Guru3D só deve abrir quando solicitada. Instale manualmente e volte à janela ou use Verificar novamente.
- [ ] Com RTSS fechado, use Iniciar RTSS. Com ele aberto, confira o estado em execução. Teste outro diretório com RTSS.exe assinado, reinicie e restaure a detecção automática. Recuse arquivo inválido sem perder o caminho anterior.
- [ ] Sem rtss-cli, confira que o contador permanece disponível e o limite fica desabilitado. Com a ferramenta, confirme em jogo a aplicação do limite e sua restauração na saída e após interrupção.
- [ ] Confira textos e foco com controle em 1080p e 4K. Sem RTSS, confirme que uma sessão comum funciona.

### Atualização para 1.7.2-samsung.11

- [ ] Em uma instalação .10, verificar a oferta da .11 do repositório SENTII1337/consolemode. Conferir o nome do instalador x64 e o SHA-256 antes de atualizar.
- [ ] Repetir com o portátil em uma pasta de teste. Conferir a preservação de ConsoleMode_Data e a ausência de nova oferta da mesma versão após reiniciar.
- [ ] Verificar se o caminho do RTSS e os perfis de jogos foram preservados após a atualização.

### Atualização para 1.7.2

- [ ] Atualizar a instalação 1.7.2-samsung.10 ou .11 para 1.7.2. Conferir preservação do caminho RTSS, perfis, pareamento da TV e atalhos.
- [ ] Repetir com o portátil em uma pasta de teste. Conferir a preservação de ConsoleMode_Data e que a versão atualizada não oferece as versões antigas samsung.
- [ ] Confirmar que as futuras versões numéricas são oferecidas em SENTII1337/consolemode.

### Restauração do vídeo do RDR2 após a sessão

- [ ] Voltar ao PC com o jogo aberto. Confirmar que o arquivo de recuperação marca a restauração pendente uma vez, sem alterar a data de gravação a cada dois segundos.
- [ ] Fechar o jogo e confirmar que o vídeo do PC volta, mantendo as outras opções gráficas. Repetir depois de reiniciar o Console Mode enquanto o jogo ainda está aberto.
- [ ] Com o arquivo da pasta de testes bloqueado, confirmar tentativas espaçadas. Desbloquear e verificar a conclusão automática. Iniciar outra sessão e conferir que uma tentativa antiga não altera a nova sessão.

### Limites dos arquivos de recuperação

- [ ] Em uma cópia portátil de teste, usar um session.json com mais de 8 MiB. Confirmar que o aplicativo abre, mostra o aviso de restauração e exige uma escolha antes de iniciar outra sessão.
- [ ] Selecionar o uso da área de trabalho atual e verificar que o diário original permanece intacto na pasta recovery. Conferir também o aviso de RTSS com uma cópia de teste acima de 64 KiB.

### Restauração após renumeração de telas

- [ ] Com uma saída sem MonitorID e com caminho de dispositivo, trocar a numeração durante uma sessão. Ao voltar, verificar que a tela original recebe o modo correto e que uma tela nova continua ligada.
- [ ] Em uma cópia de teste de um backup antigo, duplicar uma seção ou interromper o arquivo após o título da última seção. A restauração deve ficar pendente e não pode desligar a TV.

### Cópia de telas no diário

- [ ] Em uma pasta portátil de teste, interromper a sessão e mover as cópias avulsas de layout e metadados para uma pasta segura. Reiniciar e verificar a restauração do primário, posições, rotação e modo usando o diário.
- [ ] Conferir que um diário anterior sem o campo displays ainda utiliza as cópias avulsas. Um diário novo com seção de tela incompleta deve continuar pendente.

### Primeira abertura da tela Início

- [ ] Iniciar com `--tray`. Abrir e fechar a prévia pelo atalho sem exibir a janela principal. Em seguida, abrir pela bandeja e conferir os aplicativos, o idioma configurado e o foco do controle.
- [ ] Alternar entre janela e tela cheia, ocultar e reabrir três vezes. Verificar barra de título, relógio, ações únicas do controle e alinhamento em 1080p e 4K com escalas diferentes.
- [ ] Iniciar normalmente com e sem animação. Testar `--start` com o menu nativo na TV e com configuração incompleta, que deve abrir a janela sem iniciar o jogo. Conferir o retorno à área de trabalho.

### Integridade do auxiliar do RTSS

- [ ] Em uma cópia portátil de teste com o aplicativo fechado, truncar `ConsoleMode_Data/tools/rtss-cli.exe`. Reabrir e conferir a restauração do SHA-256 indicado em `src/ConsoleMode/Assets/rtss-cli.sha256`. Verificar a cópia anterior com sufixo `.bak-…` e a ausência de regravações em um segundo início.
- [ ] Testar com o arquivo bloqueado e com uma cópia que tenha o mesmo tamanho e bytes diferentes. O aplicativo deve abrir, sem executar uma cópia inválida. Sem o auxiliar, testar o contador de FPS e a restauração pendente assim que o auxiliar voltar.
- [ ] Numa pasta de teste, executar `build/Get-RtssCli.ps1 -TargetDir <pasta>` e repetir com `-Offline`. Corromper apenas o arquivo de teste e conferir que ambos os comandos recusam o cache sem substituir seu conteúdo.

### Início assíncrono do contador

- [ ] Com RTSS instalado e fechado, selecionar um contador detalhado e deixar o limite em zero. Abrir o iniciador, verificar se o contador aparece assim que o RTSS estiver pronto e se há apenas uma instância do RTSS.
- [ ] Trocar de estilo durante a abertura, sair imediatamente e iniciar outra sessão com contador externo. Não deve aparecer um contador da sessão anterior nem persistir a ocultação do Afterburner.
- [ ] Repetir com limite de FPS configurado e conferir a restauração do valor e do estado do limitador ao sair.

### Volta ao menu nativo com mudança de tela

- [ ] Iniciar uma sessão pelo menu interno, abrir um iniciador e trocar a posição da TV. Fechar o iniciador e confirmar que o menu usa as coordenadas novas, inclusive com coordenadas negativas.
- [ ] Deixar um monitor do PC ativo, desconectar a TV e tentar reabrir o menu pelo controle e pela bandeja. Conferir o aviso, a opção de voltar ao PC e a ausência dos controles de HDR e resolução para o monitor substituto.
- [ ] Pressionar Home duas vezes, alternar para o menu da sessão e solicitar uma restauração durante a consulta das telas. Uma consulta atrasada não deve reabrir a janela após o retorno ao PC.

### Áudio ao conectar o controle e abrir o menu

- [ ] Selecionar áudio automático da TV. Conectar o DualSense ou o controle Xbox antes de o HDMI aparecer. Conferir se o aplicativo aguarda a TV e se a saída do controle continua disponível na seleção manual.
- [ ] Testar uma TV que já estava ligada, conectar o controle durante a espera e confirmar a escolha da TV após o prazo de dez segundos. Testar também com um receptor conectado depois.
- [ ] Com duas saídas de nome igual, desconectar e reconectar a escolhida. Verificar seleção, volume, mudo e restauração das três funções de áudio. Sem saída ativa, conferir que o menu continua acessível.
- [ ] Na tela de configurações, conferir que as saídas desconectadas continuam visíveis depois de usar o menu da sessão.

### Detecção paralela na inicialização

- [ ] Abrir o aplicativo com uma instalação personalizada de Playnite e RTSS. Atualizar as telas e conferir dispositivos de áudio, limite de FPS, seleções de monitor e disponibilidade dos iniciadores.
- [ ] Reabrir com uma restauração pendente em perfil de teste. Confirmar que os dispositivos correspondem ao estado após a recuperação e que o início automático aguarda a conclusão da leitura.

### Cortinas pretas e fila da interface

- [ ] Executar a sessão com a TV em 4K e monitores à esquerda e acima dela. Selecionar a cortina preta e uma resolução diferente. Confirmar que apenas os monitores escolhidos ficam pretos e que a confirmação continua visível na TV.
- [ ] Encerrar por Esc, pela bandeja e pelo menu da sessão. Fechar uma cortina com Alt+F4 antes de sair e confirmar que nenhuma janela de outro aplicativo é afetada.
- [ ] Em ambiente de teste, atrasar a fila da interface durante a criação das cortinas por mais de dez segundos. Ao voltar, não deve surgir uma nova cortina nem iniciar um monitoramento antigo. A limpeza de uma sessão anterior deve continuar na fila.

### Janelas do menu nas versões de 32 e 64 bits

- [ ] Executar `dotnet test tests/ConsoleMode.Tests/ConsoleMode.Tests.csproj --arch x86` no Windows com runtime x86, além do conjunto x64. Os testes nativos registram a classe de cortina e removem a borda de uma janela de teste oculta.
- [ ] Abrir o menu, conferir a dica da sessão, as janelas em Alt+Tab e os ícones de dois programas com tamanhos diferentes em x86 e x64. Repetir em ARM64 nativo quando disponível.

### Pausa do mouse pelo controle

- [ ] Com o controle em repouso, inclinar levemente o analógico esquerdo na diagonal até o cursor começar a se mover. Confirmar que o controle assume o mouse mesmo com cada eixo abaixo de 0,18. Repetir com desvio do analógico direito abaixo de 0,3 em cada eixo, inclusive na diagonal. Esse desvio não deve assumir o mouse de outro controle.
- [ ] Ativar o mouse pelo controle. Arrastar uma janela e abrir o menu sem soltar o botão. Confirmar que o arraste termina e que o cursor fica parado ao navegar no menu.
- [ ] Fechar o menu mantendo A ou X pressionado. Soltar sem clicar na janela do jogo. Confirmar que um novo toque funciona e que o cursor não salta.
- [ ] Abrir e fechar o menu rapidamente, depois encerrar uma sessão com o menu aberto. Confirmar que nenhum botão fica pressionado e que o mouse funciona na próxima sessão.

### Relatórios repetidos de controles PlayStation

- [ ] Conectar um DualSense ou DualShock 4 por USB e por Bluetooth. Manter um atalho pressionado com os analógicos parados e conferir que ele é reconhecido uma vez. Soltar e repetir.
- [ ] Mover um analógico por vez com o mouse pelo controle ativo e testar os botões durante o movimento. Com dois controles, desconectar um e reconectá-lo com um botão pressionado.
- [ ] Deixar o controle parado e conferir se o estado da bateria ainda muda ao iniciar ou interromper a carga.

### Instalação interativa do RTSS

- [ ] Em uma máquina de teste sem RTSS, confirmar a instalação com WinGet. Deixar o assistente aberto por mais de cinco minutos. Conferir se as configurações voltam a responder sem encerrar o instalador.
- [ ] Usar **Verificar novamente** várias vezes com o assistente aberto. Confirmar que há uma única instalação e que o Guru3D não é oferecido. Concluir o assistente e conferir a versão detectada.
- [ ] Repetir cancelando a instalação ou sem o pacote disponível. Após a saída do WinGet, conferir que a oferta de abrir o Guru3D exige confirmação e ocorre uma única vez.
- [ ] Abrir o seletor de RTSS.exe e iniciar uma sessão por atalho. Concluir a seleção e confirmar que o caminho salvo não foi substituído durante a sessão.

### Atualizações do fork

- [ ] Sem publicar versões, executar os testes `UpdateSelectionTests` com exemplos locais do feed. Conferir os cenários de beta sem marcação, versão numérica, rótulo antigo, pacote do fork e entrada inválida antes de uma versão válida.
- [ ] Conferir em uma versão estável que a opção de versões de teste continua desativada por padrão e que **Verificar atualizações** não inicia a instalação sem confirmação.

### Contador de hardware com RTSS indisponível

- [ ] Ativar a exibição detalhada e confirmar que os números são atualizados com o RTSS aberto. Repetir com a economia de recursos.
- [ ] Fechar o RTSS durante uma sessão de teste. Aguardar um minuto e abri-lo novamente. Quando a área do contador voltar a aceitar dados, aguardar até dez segundos pela próxima tentativa e mais cerca de um segundo pela primeira amostra.
- [ ] Ocultar o contador ou encerrar a sessão durante as tentativas. Confirmar que os dados da sessão antiga não reaparecem. Repetir alternando entre os estilos simples e detalhado.

### Limpeza do contador do RTSS

- [ ] Com o RTSS e outro cliente de sobreposição ativos, alternar entre o contador detalhado e a opção de ocultá-lo. Verificar se o contador do Console Mode desaparece quando o RTSS volta a aceitar gravações após um breve bloqueio.
- [ ] Alternar rapidamente para outro estilo ou iniciar outra sessão logo depois de encerrar a anterior. Após um segundo, confirmar que o contador mais recente continua visível.
- [ ] Encerrar a sessão com o RTSS fechado. Conferir se ele continua fechado e a área de trabalho volta normalmente.

### Pacote portátil em pasta

- [ ] Em cópias de teste, migrar um perfil antigo com recuperação pendente de HDR, VRR, modo de foco, teste de vídeo e cursor. Confirmar a preservação das cópias e do pareamento Android TV do usuário atual. Depois de concluir a recuperação, reiniciar e conferir que os arquivos antigos não reaparecem no novo perfil.
- [ ] Em mídia sem ACLs privadas ou com a pasta portátil sem permissão de escrita, confirmar o uso dos dados locais do usuário e a disponibilidade do auxiliar RTSS nessa mesma pasta. Conferir que arquivos de outro usuário não são importados.
- [ ] Usar um iniciador personalizado com pasta de trabalho `.` ou uma subpasta relativa, além de um caminho absoluto. Confirmar que o processo do GOG e o REDlauncher autorizado são reconhecidos no mesmo local usado para executar o jogo.
- [ ] No Windows com o SDK .NET 8, executar `.\build\Publish-ConsoleMode.ps1 -Target PortableZip` sem o Inno Setup. Conferir se o ZIP inclui uma única pasta com a versão e contém `ConsoleMode.exe`, `ConsoleMode.dll` e as bibliotecas. Confirmar a ausência de `ConsoleMode.installed` e `ConsoleMode_Data`.
- [ ] Em uma conta de teste, extrair todo o ZIP, abrir o aplicativo e mudar o idioma. Fechar, reabrir e conferir a configuração em `ConsoleMode_Data` junto ao EXE. Verificar se os dados de uma instalação anterior continuam intactos.
- [ ] Simular uma nova versão com instalador e EXE portátil. A ação de download do ZIP deve abrir a página do fork sem trocar o EXE. Testar também a atualização normal do instalador e do EXE único em ambientes separados.
- [ ] Se o EXE único falhar antes da abertura do aplicativo, registrar o módulo e o código de erro no Visualizador de Eventos. Comparar a inicialização do ZIP e do instalador mantendo todas as proteções do sistema ativas.

### Lista de telas vazia com o PC bloqueado

- [ ] Em uma conta de teste, iniciar o Console Mode minimizado quando o Windows ainda não fornecer telas. Confirmar no log a leitura de zero telas. Sem interagir, conferir que a consulta não entra em repetição.
- [ ] Desbloquear o PC e abrir a janela. A lista deve reaparecer com a TV escolhida, sem aviso de lista vazia e sem alterar os outros ajustes. Alternar entre janelas com a lista já preenchida e conferir que não há novas consultas desnecessárias.
- [ ] Repetir tentando iniciar pelo controle ou pela bandeja. Abrir a janela ao mesmo tempo e verificar uma única consulta, sem iniciar a sessão duas vezes.
- [ ] Com a TV salva desligada e sem controle remoto da TV, confirmar que o programa não escolhe o monitor do PC no lugar dela. Repetir com uma configuração recuperada da cópia de segurança e conferir se o aviso de revisão continua impedindo o início automático.
- [ ] Durante o bloqueio e o desbloqueio do Windows, verificar se uma janela iniciada na bandeja continua oculta até o usuário pedir para abri-la.


### Componente opcional de entrada e launchers Steam

- [x] Na VM isolada, iniciar o LAB assinado pelo registro de acessibilidade após boot e entrar com senha usando o controle e o teclado nativo. O transporte foi o transporte de teste Hyper-V, sem envio de entrada no host.
- [x] Na mesma VM, o usuário confirmou bloqueio seguido de desbloqueio com PIN, teclado contido na tela e movimento contínuo do direcional, inclusive retorno da borda e diagonais.
- [ ] Repetir com outro usuário Windows e alternar contas; conferir uma única instância por conta, sessão e desktop. Testar reconexão com botão mantido e remoção do componente, preservando outras tecnologias assistivas.
- [ ] Em outra instalação de teste autorizada, verificar USB e Bluetooth nativos antes da entrada, Xbox e PlayStation. O transporte LAB não prova esses transportes. Não instalar no PC principal durante esta etapa.
- [ ] Iniciar Cyberpunk 2077 e The Witcher 3 da biblioteca Steam no Big Picture. Confirmar mouse automático no REDlauncher, na instalação padrão por usuário e na pasta do jogo; ao entrar no jogo ou trocar de janela, o mouse automático deve parar.
- [ ] Repetir com atalho Galaxy/GOG adicionado ao Steam, incluindo encaminhamento para Galaxy já aberto. Conferir nuvem, mods, escolha de renderizador, retorno ao Big Picture e encerramento da sessão.
- [ ] Desativar a opção de mouse automático durante a leitura de metadados; não deve reaparecer um perfil antigo. Se Steam Input já controlar o mouse, desligar a opção e conferir ausência de movimento duplicado. Testar PS / Guide do Steam e o atalho separado do Console Mode.


### Interface nova: Início e menu da sessão

- [ ] Na TV, a cerca de 3 m, ler as três abas, os diálogos e o aviso "Está vendo esta tela?". Conferir o item em foco com HDR ligado e com o contraste alto do Windows.
- [ ] No Início, passar pelos iniciadores com ◀ ▶, também segurando: o nome e a paisagem acompanham o foco sem piscar, e a fileira rola quando há muitos apps. No "+", o nome é o de adicionar app. Repetir com capas do Steam, só gradiente e uma imagem própria clara.
- [ ] Com o modo de poucos recursos, iniciar um jogo e voltar: as paisagens somem da memória e reaparecem.
- [ ] No Início, apertar A / ✕ num iniciador: a sessão começa nele. Repetir com ☰ e com o mouse. Um segundo toque durante a preparação não pode iniciar outra sessão.
- [ ] Abrir o menu da sessão sobre um jogo em janela sem borda, em 1080p e 4K e com escalas do Windows diferentes. O painel fica à esquerda, inteiro, com cantos arredondados, e o jogo continua visível ao lado.
- [ ] Passar pelas três abas com LB / RB e F2. Conferir que o foco cai na primeira linha e que "Voltar ao PC" nunca recebe o foco sozinho, nem com a lista de janelas vazia.
- [ ] No volume, segurar ◀ ▶ e apertar A / ✕. Conferir o valor no Windows e o mudo.
- [ ] Na aba Janelas, trocar para outra janela e fechar uma com X / □. Cancelar deve voltar à mesma linha.
- [ ] Desligar a TV durante a sessão: o painel abre no monitor principal e "Voltar ao PC" restaura a mesa.
- [ ] Fazer o tour do menu inteiro com o controle: ele troca de aba sozinho e o balão não cobre a linha explicada.

### Refatoração de amostras e atalhos

- [ ] Com o aplicativo na bandeja, ligar um controle Xbox e esperar um segundo. Um novo toque no Guide deve funcionar. Repetir com o mouse pelo controle ligado e desconectar e reconectar durante o uso: o cursor deve voltar em até cerca de um segundo.
- [ ] Em um ambiente de teste, instalar o pacote com código pré-compilado e extrair o ZIP. Abrir pela primeira vez e de novo, percorrer Início, Sessão e Sistema e atualizar a partir da versão anterior. Conferir que o tempo até a janela aparecer não piorou.
- [ ] Na próxima rodada autorizada, repetir o mouse com um e dois controles: primeiro clique após repouso, troca de dono, reconexão com botão mantido, arraste e abertura/fechamento do menu. Conferir que os gestos e intervalos continuam iguais.
- [ ] Em VM autorizada, conferir senha/PIN, movimento contínuo do direcional e troca do controle após reconstruir o módulo. O benchmark de amostras não substitui USB/Bluetooth nativos antes da entrada.
- [ ] Em perfil de teste, usar um jogo Steam sem atalho correspondente e vários atalhos GOG. Alternar jogos e conta ativa; atualizar um atalho pelo Steam e confirmar nova leitura. Conferir um executável de teste indisponível que reaparece sem alterar o VDF.

### Gestos PS / Guide — verificação física

- [ ] Com a nova compilação na bandeja, dar um toque no PS/Guide na área de trabalho: abrir Big Picture. No jogo Steam, conferir a sobreposição normal do Steam sem mudar para Big Picture.
- [ ] Dar dois toques rápidos: mostrar a janela principal do Console Mode sem iniciar sessão, trocar telas ou abrir sua sobreposição. Conferir com Steam Input ativo. O Steam continua recebendo o botão físico.
- [ ] Segurar PS/Guide por menos de 5 segundos: não abrir a sobreposição do Console Mode. Segurar 5 segundos: abrir uma vez; continuar segurando e soltar sem novas ações. Repetir fora da sessão e dentro dela.
- [ ] Desconectar durante o gesto, reconectar com PS mantido, bloquear/desbloquear Windows e abrir a captura de atalho. Só um novo gesto após soltar pode funcionar. Repetir com dois controles e espelho XInput.
- [ ] Desligar o modo de gestos, conferir os atalhos antigos e reiniciar a compilação com perfil de teste. A preferência deve persistir. Repetir Sony USB/Bluetooth e Xbox quando disponíveis.

### Versão em Rust (`crates/`)

Nada abaixo foi observado em um PC de verdade ainda. Fazer primeiro com uma cópia da pasta de dados e o atalho de emergência (Ctrl + Alt + Shift + R) à mão.

- [ ] Compilar com `cargo build --release -p cm-app` e abrir com o Console Mode 1.7 fechado. A janela aparece, o ícone fica na bandeja e uma segunda abertura traz a mesma janela.
- [ ] Primeira configuração: escolher tela, som e iniciador só com o controle, voltar um passo, pular e repetir em Sistema → Geral.
- [ ] Entrar e sair do modo console três vezes seguidas, com cada forma de desligar as outras telas. Telas, som, ícones, ponteiro, HDR e VRR voltam ao que eram.
- [ ] Não responder à pergunta "Você vê esta tela?": a mesa volta sozinha.
- [ ] Encerrar o processo durante uma sessão e abrir de novo: aparece a restauração, e ela funciona. Repetir com a restauração automática desligada.
- [ ] Painel lateral sobre um jogo sem borda em 1080p e 4K, com escalas do Windows diferentes: três abas com LB / RB, troca e fechamento de janelas, volta ao jogo com o foco certo.
- [ ] Trocar resolução, taxa e HDR pelo painel, uma vez confirmando e outra sem responder.
- [ ] Bloquear o Windows, trocar de conta e suspender o PC antes, durante e depois de entrar no modo console.
- [ ] Desligar a TV durante a sessão: aparece o aviso e a volta à mesa funciona.
- [ ] Controles Xbox e PlayStation por cabo e Bluetooth: símbolos, gestos do botão PS / Guide, mouse pelo controle, gravação de atalho e teste do controle.
- [ ] Teclado na tela com letras acentuadas em português, polonês e russo.
- [ ] Narrador nas três abas, em uma lista, em uma pergunta e no painel.
- [ ] Texto em 150%, alto contraste, temas claro e preto, e animações reduzidas.
- [ ] Mover a janela entre telas com escalas diferentes, minimizar para a bandeja e trazer de volta.

Depois da otimização (dezembro de 2026). O que está marcado como visto em Wine foi visto só lá, com controle e telas de mentira; em um PC de verdade tudo ainda precisa ser feito.

- [ ] Encerrar o Windows durante uma sessão: a mesa volta antes do desligamento, e o próximo início não pede restauração. (Visto em Wine.)
- [ ] Encerrar o `ConsoleMode.exe` pelo Gerenciador de Tarefas durante uma sessão. Há dois processos com esse nome: o maior é o programa, o pequeno é o vigia. Ao encerrar o maior, telas, som e ícones voltam em cerca de um segundo. (Visto em Wine.) Encerrar só o vigia não muda nada na sessão.
- [ ] Desligar o PC pelo botão durante uma sessão: depois de entrar na conta, a restauração começa sozinha, uma vez, e a entrada temporária `ConsoleModeRecovery` some da inicialização.
- [ ] Repetir a restauração com três telas, uma delas desconectada enquanto o PC estava desligado.
- [ ] Conectar, desconectar e reconectar o controle por cabo e Bluetooth, na mesa, no menu e em um jogo. Ele responde logo, sem abrir o programa de novo.
- [ ] Mouse pelo controle: segurar A para arrastar uma janela e desligar o controle no meio. O botão do mouse é solto.
- [ ] Gravar um atalho com três botões, soltando um antes dos outros. Só entram os que estiveram juntos. Repetir com o Steam aberto, que cria uma cópia virtual do controle.
- [ ] Com o Gerenciador de Tarefas aberto em outra tela, deixar o programa 10 minutos na bandeja e 10 minutos atrás de um jogo: o uso de CPU fica em 0% e a memória não cresce.
- [ ] Abrir e fechar a janela dez vezes e esperar um minuto na bandeja: a memória volta para perto do valor inicial e o uso da GPU fica em 0%.
- [ ] Iniciar e fechar um jogo pelo Big Picture: o perfil do jogo entra e sai em cerca de um segundo. Fechar o Big Picture termina a sessão.
- [ ] Repetir com Playnite, modo Xbox, Epic e um jogo que abre outro iniciador antes.
- [ ] Limite de FPS e contador com o RTSS fechado antes da sessão: ele é aberto para a sessão e fechado depois.
- [ ] HDR no Windows 11 24H2 ou mais novo, com e sem o gerenciamento automático de cores. O estado anterior volta ao sair.
- [ ] Voltar ao jogo pelo painel com um iniciador ainda aberto atrás dele: o foco vai para o jogo, não para o iniciador.
- [ ] Ocultar os ícones da área de trabalho, sair do programa durante a sessão e conferir a posição dos ícones.
- [ ] Samsung: pareamento, ligar pela rede, entrada HDMI e, se escolhido, desligar ao sair. Desligar a TV da tomada durante a espera: a mesa volta.
- [ ] Um aplicativo de cada tipo no painel (ControlFS e JoyChromium): instalar, abrir e voltar ao jogo.
- [ ] Duas contas do Windows com o programa aberto: a segunda não vê nem muda nada da primeira, e trocar de conta durante uma sessão pausa os controles.
- [ ] Um jogo com proteção contra trapaça (somente leitura do que o jogo mostra; o programa não injeta nada): ele inicia e joga normalmente com a sessão ativa.
- [ ] Danificar de propósito uma cópia de `config.json`, `session.json` e `library-history.json`: o programa abre, guarda o arquivo ruim e oferece uma saída.
