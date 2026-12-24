# Histórico de alterações

Notas em português do Brasil; a versão em inglês (Estados Unidos) fica em `CHANGELOG.en-US.md`. Antes de publicar uma versão, adicione uma seção `## [VERSÃO]` com o changelog daquela versão **nos dois arquivos**. O workflow publica as duas seções correspondentes à tag na mesma release e falha se faltar alguma.

## [Unreleased]

- A interface tem um desenho novo, do Início aos diálogos, com o item em foco contornado de branco, fácil de ver do sofá.
- No Início, o iniciador em foco ocupa a tela: uma paisagem própria, o nome grande e, embaixo, a fileira de iniciadores. O fundo Aurora virou Paisagem. Capas do Steam e imagem própria continuam disponíveis.
- No Início, A / ✕ num iniciador já começa a sessão, com o último usado selecionado. O botão Jogar agora e os cartões de atalho saíram. ☰ continua valendo, e os atalhos ficam em Sistema → Controle.
- O menu da sessão é sempre um painel ao lado do jogo, com três abas no LB / RB: Rápido, Janelas e Ferramentas. Voltar ao PC fica embaixo em todas elas.
- No volume, ◀ ▶ ajustam na hora e A / ✕ deixa no mudo, sem entrar num modo de ajuste.
- Ao fechar uma janela pelo menu da sessão, o contorno branco mostra a opção em foco na pergunta e a janela em foco na volta.
- As descrições do explorador de arquivos e do navegador no menu da sessão aparecem inteiras e acompanham a troca de idioma.
- Textos longos não aparecem mais cortados nos botões do tour do menu da sessão nem nos valores da aba Sessão.
- Leitores de tela anunciam o nome das categorias e dos ajustes de Sistema e das linhas do menu da sessão.
- O último passo do tour do menu da sessão mostra o texto do botão, e não mais `[GotIt]`.
- Se o Windows for bloqueado ou mostrar um aviso do UAC durante o início da sessão, o Console Mode volta à mesa ao desbloquear, em vez de deixar as telas trocadas sem um jeito de voltar.
- Uma restauração recusada pelo Windows durante o bloqueio é tentada de novo, e a sessão continua sendo acompanhada. Os atalhos do controle voltam sozinhos depois de um aviso do UAC.
- As versões do instalador e do ZIP abrem mais rápido porque o código já vem compilado. Em um PC de teste, a inicialização oculta caiu de 587 para 464 ms e a primeira abertura do Início de 224 para 142 ms. Esses downloads ficam cerca de 20% maiores. O EXE portátil único não mudou.
- Os gestos PS / Guide e o mouse pelo controle usam menos CPU quando há entradas de controle vazias. Eles podem levar até um segundo a mais para reconhecer um controle Xbox recém-conectado.

## [1.7.5]

- Os perfis e o histórico ficam em Sistema → Ao entrar no modo console. A aba Biblioteca foi removida. (#4)
- As três abas são Início, Sessão e Sistema. Os dados salvos foram preservados. Abra os jogos pelo iniciador escolhido. As antigas opções de página inicial agora levam ao Início. Ao fechar uma caixa de diálogo, o foco volta ao ajuste que você abriu. (#4)
- A busca fica acima das categorias. O teclado na tela substitui o texto selecionado e apaga o caractere anterior ao cursor, inclusive acentos combinados e emojis. O rodapé de Sistema e o seletor do executável do Playnite têm rótulos mais claros. (#4)
- A leitura do controle reutiliza os buffers. Buscas repetidas de atalhos do Steam reaproveitam os dados sem alterações e continuam verificando executáveis indisponíveis. (#3)
- Pressione PS / Guide uma vez para abrir o Steam Big Picture na área de trabalho ou a sobreposição do Steam no jogo. Pressione duas vezes para mostrar o Console Mode ou segure por cinco segundos para abrir a sobreposição dele. Você pode desativar os gestos nos ajustes do controle. (#2)
- Importe atalhos de jogos com argumentos e pastas de trabalho. Em sessões Steam Big Picture, o mouse pelo controle pode ser ativado para atalhos GOG compatíveis e para o REDlauncher de Cyberpunk 2077 e The Witcher 3. Desative a opção se o Steam Input já controlar o cursor. Ainda faltam testes dos gestos com controles físicos e do foco do iniciador. (#2)
- Bloquear o Windows ou trocar de usuário pausa os atalhos e o mouse pelo controle. Os perfis portáteis são separados por usuário do Windows e preservam os arquivos de recuperação de vídeo, a recuperação do cursor e o pareamento do Android TV. (#2)
- O componente opcional de entrada no Windows é um experimento separado em máquina virtual. Os pacotes desta versão não o instalam. (#2)

## [1.7.5-beta.1]

- PS / Guide usa um toque para o Steam, dois para mostrar a janela do Console Mode e cinco segundos pressionado para sua sobreposição. No jogo, a sobreposição do Steam permanece com o Steam. O modo pode ser desativado nos ajustes do controle. (#2)

- As sessões Steam Big Picture podem ativar o mouse pelo controle nos atalhos GOG compatíveis e no REDlauncher das edições Steam instaladas de Cyberpunk 2077 e The Witcher 3. A instalação padrão do REDlauncher por usuário é reconhecida; Steam e jogos mantêm seus controles. Uma opção permite desativar a função quando o Steam Input já fornece o mouse. (#2)
- Um componente opcional de acessibilidade permite usar a seleção nativa de contas e o teclado do Windows, com movimento contínuo pelo direcional. Senha e desbloqueio com PIN passaram por testes em VM isolada; os transportes nativos do controle antes da entrada continuam em teste. O instalador principal não instala esse componente. (#2)

- A migração do perfil portátil preserva as cópias de HDR, VRR, modo de foco e teste de vídeo, o marcador de recuperação do cursor e o pareamento do Android TV. O auxiliar do RTSS acompanha a pasta de dados alternativa escolhida. (#2)
- O acompanhamento do GOG e o mouse automático do iniciador usam a mesma pasta de trabalho normalizada da execução do jogo, inclusive com caminhos relativos. (#2)
- Fechar uma janela também encerra a consulta de sessão quando não foi possível registrar os avisos do Windows. (#2)
- A seleção do controle para o mouse usa a zona morta radial do cursor e a zona morta de cada eixo de rolagem. Movimentos diagonais leves respondem e o desvio do analógico direito não assume o controle antes da hora. (#2)
- As sessões Windows separam processos, comandos locais e dados portáteis por usuário. Bloquear ou trocar de conta pausa os atalhos e o mouse pelo controle. (#2)
- O cursor usa um único controle por gesto e informa quando o Windows recusa a entrada. O retorno do menu exige soltar os botões. (#2)
- Atalhos de jogos podem ser importados com argumentos e pasta de trabalho. O mouse automático fica limitado ao iniciador escolhido e o acompanhamento do GOG identifica a imagem do jogo sem encerrar o Galaxy. (#2)

- A busca de ajustes agora aparece acima das categorias na aba Sistema. (#2)

### Testes e limitações

- 2.153 testes passaram em Debug e Release no Windows; a compilação WinUI x64 terminou sem avisos ou erros.
- Os novos gestos físicos PS / Guide e o cursor automático REDlauncher ainda precisam de testes em hardware. Um fluxo de jogo Steam bem-sucedido não comprova que o cursor veio do Console Mode em vez do Steam Input.
- Senha e desbloqueio com PIN passaram em VM isolada com transporte de controle LAB. USB/Bluetooth nativos antes da entrada, Xbox, troca de contas e remoção ainda estão em teste. O componente de entrada está apenas no código e não faz parte destes pacotes.
- Esta é uma prévia. Instalações estáveis só a recebem com versões de teste ativadas; a atualização do ZIP portátil é manual.

## [1.7.4]

- Os ajustes rápidos abrem mais depressa. As dicas do controle e a descrição da bateria acompanham o tipo de controle e o idioma. (#1)

- As listas de modos de vídeo e saídas de áudio são carregadas ao abrir cada opção. O menu verifica o RTSS em segundo plano durante a sessão e dispensa a consulta na prévia. O contador de FPS continua disponível com o RTSS mesmo sem o utilitário de limite. (#1)

- Alterar um ajuste mantém o Playnite portátil selecionado mesmo com a unidade desconectada. Ao remover **Jogar aqui**, a tela de jogo fica sem atribuição e as demais mantêm suas funções após atualizar a lista. (#1)

- O limite de FPS personalizado abre um editor em Sessão e Sistema. Só um número válido e confirmado altera o limite. O menu inclui os valores personalizados e os perfis de jogo respeitam a disponibilidade do `rtss-cli`. A escolha explícita **Sem limite** suspende temporariamente um limite já ativo no RTSS. (#1)

- Samsung e Android TV guardam endereços de ativação separados. O assistente mantém o Android TV se o controle da Samsung ficar desmarcado. Uma nova busca preserva os dados conhecidos da mesma TV e informa falhas ao salvar. O resumo de HDMI indica a escolha manual. (#1)

- O toque curto vale apenas para o botão PS / Xbox Guide sozinho. Se o Windows recusar uma alteração da Game Bar ou da inicialização, o botão mantém o estado anterior. Os valores ligado e desligado acompanham a troca de idioma. (#1)

- Durante a sessão, o menu nativo permite abrir os ajustes de atalhos e da interface. As ações de configuração indisponíveis ficam desabilitadas até a volta ao PC. (#1)

- A busca de atualizações mostra a versão correta, remove ações de instalação desatualizadas e respeita mudanças na opção de versões beta durante a consulta. (#1)

## [1.7.3]

- O Início agora mostra **Jogar agora** ao lado de **…**. O início da sessão verifica a tela e o teste de conexão da TV continua disponível separadamente em Sistema.

- Antes de abrir o inicializador, inclusive o Big Picture, o Console Mode ajusta automaticamente a configuração de vídeo existente do RDR2 ao modo confirmado pelo Windows. A restauração aguarda o fechamento do jogo e preserva alterações posteriores.

- Segure **Create + △** ou **View/Select + Y** por um segundo para abrir o painel compacto da sessão. Em perfis novos, o atalho só funciona na sessão. Após atualizar, a combinação é oferecida uma vez se o menu estiver sem atalho. As escolhas anteriores são preservadas.

- A captura de atalhos do DualSense agora lida com uma cópia parcial no XInput e relatórios Bluetooth com preenchimento. Testar controle indica Create/Select separadamente para cada fonte.

- O ajuste para acordar o PC pelo controle distingue falha na consulta, rádio Bluetooth sem opção de ativação no Windows e dispositivo já habilitado. Escolha um único dispositivo e confira o estado após a autorização do Windows.

- O menu da sessão reaproveita a janela e libera os controles, as associações de dados e a leitura do controle anterior ao fechar. A confirmação de imagem e os avisos também liberam os eventos ao fechar.

- Ao mudar o limite de FPS, o aplicativo verifica os dois ajustes do RTSS. A volta ao perfil da sessão ou à mesa preserva alterações posteriores feitas no próprio RTSS, mesmo após reiniciar.

- Escolha um plano de energia do Windows para a sessão em Sistema → Extras opcionais (experimental, desativado por padrão). A restauração respeita mudanças manuais posteriores.

- A tela de preparação aceita Voltar no controle e Esc. A dica de recuperação indica se o Windows registrou Ctrl+Alt+Shift+R. A alternativa da bandeja ocupa mais de uma linha quando necessário para mostrar o comando inteiro. A primeira sessão após mudar HDR ou VRR também pede confirmação da imagem.

- Abra a pesquisa com X ou Quadrado, ou Ctrl+F, em Sistema ou Biblioteca. O teclado na tela traz os alfabetos latino e cirílico. Ao selecionar um ajuste, o foco vai até ele.

- Escolha Início, Biblioteca ou favoritos como página inicial em Sistema → Aplicativo. O iniciador e os atalhos de inicialização mantêm suas ações.

- Testar controle identifica as fontes de entrada ativas, mostra conexão e bateria quando conhecidas e explica conflitos entre atalhos. Baterias sem identificação correspondente aparecem separadas.

- Depois da reconexão do controle, é preciso soltar os botões já pressionados para disparar um atalho. Os atalhos globais ficam suspensos durante o teste de controle em primeiro plano.

- O histórico local opcional guarda até 100 sessões concluídas. Consulte o tempo confirmado e as médias de CPU e GPU do PC quando houver medições do contador RTSS. Exclua uma partida ou todo o histórico na Biblioteca.

- Os seletores de tela e de perfil distinguem 59,94 de 60 Hz nas telas ativas. O driver valida as frequências exatas, que também ficam na cópia de recuperação. As preferências inteiras existentes continuam válidas.

- Confirme em 15 segundos as mudanças de vídeo dos perfis e do menu da sessão. Fora da sessão, o menu guarda uma cópia temporária antes da mudança. Ao fechar o jogo, ajustes posteriores de vídeo, áudio e FPS são preservados.

- Edite resolução, frequência, HDR, áudio, FPS e argumentos de abertura pelo cartão da biblioteca. Remova ajustes individuais no menu da sessão ou redefina o rascunho antes de salvar. A abertura direta de programas exige a correspondência do executável verificado.

- O repouso da Samsung é experimental e vem desativado. Exige ativação confirmada, mesma TV, certificado e HDMI e área de trabalho restaurada com uma única tela principal diferente e sem pendências. O teste não coloca a TV em repouso.

- Salve por TV Samsung as tentativas de despertar, o tempo de confirmação de energia e HDMI e a entrada HDMI opcional. Cancele testes e veja a última etapa confirmada. A descoberta pede uma escolha quando o endereço salvo deixa de corresponder.

- Alterne entre o menu completo da sessão e os ajustes rápidos com LB/RB, L1/R1 ou F2. Use a lista filtrada de janelas para voltar a um jogo em execução. A identidade da janela e o foco são verificados novamente antes de fechar o menu.

- Abra Biblioteca entre Início e Sessão para buscar jogos instalados do Steam, ordenar por atividade recente ou favoritos, adicionar um EXE ou importar um atalho .url do Steam ou Playnite. O Console Mode mantém o iniciador padrão e carrega as capas locais ao navegar. A leitura automática de metadados ignora caminhos relativos e unidades de rede. Reutiliza até 12 imagens até você atualizar a lista ou sair da biblioteca. Uma falha de leitura do Steam deixa de bloquear novos pedidos indefinidamente. Antes de voltar ao primeiro plano, a biblioteca confere se há outro jogo.

- A sessão acompanha cada função de áudio do Windows mesmo se a troca for interrompida. Mudanças manuais são preservadas quando as duas saídas continuam conectadas, inclusive em dispositivos de mesmo nome. O log oculta nomes de usuário, credenciais e arquivos pessoais antes de gravar. O relatório também esconde caminhos de aplicativos personalizados em registros antigos. Salve um relatório atualizado em arquivo de texto na aba Sistema.

- Cancele a preparação pela janela, bandeja ou atalho do controle. Ctrl+Alt+Shift+R pede a restauração durante a sessão ou com uma cópia pendente. Após retomar o PC ou mudar de tela, o menu pode oferecer a restauração na tela disponível. O fechamento do Steam ou Playnite antes da primeira janela tem um período de tolerância.

- Se o Windows não encontrou telas, o Console Mode consulta a lista novamente ao voltar para o primeiro plano ou tentar iniciar uma sessão pela bandeja ou pelo controle. Pedidos simultâneos usam a mesma consulta e preservam a TV escolhida.

- A compilação para Windows agora inclui um ZIP portátil para sistemas em que o EXE autoextraível não abre. O ZIP salva as configurações em ConsoleMode_Data e abre a página de versões do fork para a atualização manual do conjunto de arquivos.

- Quando outro cliente bloqueia a sobreposição do RTSS ao sair ou trocar de estilo, o Console Mode tenta limpá-la mais duas vezes, preservando a sessão ou o estilo mais recente.

- O contador espera menos por um espaço ocupado no RTSS. Após duas falhas de gravação, libera os contadores de CPU e GPU, reduz a frequência das tentativas e retoma com novas amostras.

- Versões estáveis respeitam a preferência por versões de teste mesmo quando um beta ou candidato a lançamento aparece como estável no GitHub. Dados inválidos de uma versão e números grandes demais deixam de interromper a verificação inteira.

- As configurações voltam a ficar disponíveis se o WinGet demorar mais de cinco minutos. Verificar o RTSS durante a instalação evita abrir outro instalador ou oferecer o Guru3D antes da hora.

- Relatórios repetidos do DualSense e do DualShock 4 deixam de atualizar botões e analógicos sem mudanças. A leitura da bateria continua independente.

- O mouse pelo controle fica em espera enquanto o menu da sessão está aberto. Fechar o menu com o botão pressionado não prolonga um arraste nem um clique anterior no jogo.

- A versão para Windows de 32 bits agora usa as funções compatíveis do sistema para o menu da sessão, avisos, alternância de janelas e ícones.

- Corrigida a criação das cortinas pretas no Windows. O aplicativo confere as posições após alterações de resolução e HDR e descarta ações de início atrasadas, mantendo a restauração na fila.

- Na inicialização e na atualização, a detecção de áudio, Playnite e RTSS ocorre em paralelo com a leitura das telas, após a recuperação de sessões interrompidas.

- A seleção automática de áudio da TV ignora os alto-falantes de controles reconhecidos pelo nome. O menu lê o volume diretamente no dispositivo padrão e a troca usa a saída atual do Windows mesmo com nomes repetidos.

- Ao voltar ao menu integrado, o aplicativo verifica a posição atual da TV. Se o Windows perder a tela de jogo, o menu da sessão permite voltar ao PC sem alterar a resolução ou o HDR de outro monitor.

- O contador de FPS opcional inicia em segundo plano. O iniciador pode abrir enquanto o RTSS prepara a sobreposição. Trocar de estilo ou encerrar a sessão cancela as tentativas pendentes.

- O limitador de FPS verifica o rtss-cli incluído no pacote antes da execução. Na inicialização, o aplicativo recupera cópias danificadas do auxiliar e do ícone da bandeja e guarda os arquivos substituídos.

- Ao iniciar na bandeja ou abrir diretamente o menu da sessão, a tela Início e o fundo só são carregados ao mostrar a janela principal pela primeira vez. A abertura continua aparecendo na inicialização normal.

- O diário da sessão agora guarda o layout e a tela principal juntos. A recuperação consegue restaurar a área de trabalho correta mesmo se os arquivos de backup separados sumirem ou forem de outra sessão.

- A restauração acompanha o caminho do dispositivo quando o Windows renumera uma tela sem identificador de registro. Seções ambíguas ou truncadas impedem a aplicação de um layout parcial.

- Arquivos de recuperação grandes ou danificados deixam de forçar uma leitura completa na inicialização. Um diário de sessão acima do limite fica disponível para arquivamento e impede uma nova sessão até a revisão.

- Enquanto o RDR2 permanece aberto após a sessão, o Console Mode registra uma única vez a restauração pendente de vídeo e espera o jogo fechar. Erros repetidos no arquivo espaçam as novas tentativas.

## [1.7.2]

- As versões passam a usar apenas números, começando pela 1.7.2. Instalações 1.7.2-samsung podem atualizar para 1.7.2 preservando as configurações.
- Os workflows do fork SENTII1337 deixam de enviar pacotes ao identificador WinGet do projeto original. Downloads e atualizações continuam em SENTII1337/consolemode.

## [1.7.2-samsung.11]

- **Configuração do RTSS** — Em **Sistema → Extras opcionais**, detecte ou inicie o RivaTuner Statistics Server. Se ele estiver ausente, confirme a instalação pelo WinGet ou use o link do Guru3D quando o pacote estiver indisponível.
- **Menor consumo em segundo plano** — O modo de baixo consumo libera imagens inativas da tela inicial e consulta o hardware com menos frequência. A medição de FPS e os atalhos do controle mantêm o ritmo normal.
- **Recuperação de tela** — Os launchers acompanham a tela selecionada quando o Windows altera a numeração. Se a TV desconectar, abra o menu da sessão em outra tela para restaurar a área de trabalho.
- **Atualizações** — O Console Mode consulta [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases) e recusa redirecionamentos da lista de versões.

### Outras mudanças desde a versão .7

- O menu da sessão verifica as telas ativas fora da interface. Se a TV ficar indisponível durante o jogo, o menu ainda permite restaurar a mesa em outra tela sem alterar o HDR ou a resolução dela.
- As janelas da Steam, do Playnite e de aplicativos personalizados agora acompanham a tela escolhida quando o Windows troca a numeração durante a abertura. Se a identificação falhar, a janela e o ponteiro ficam onde estão.
- A janela principal pausa as edições e a navegação pelo controle enquanto carrega os ajustes ou muda de modo. Ainda é possível pular a abertura e o foco volta ao fim da operação.
- Se as configurações estiverem danificadas ou ilegíveis, o início automático abre a janela principal para revisão. Isso evita que uma cópia antiga ligue outra TV ou abra um aplicativo antes da conferência.
- Novo modo de baixo consumo de recursos em Sistema → Extras opcionais. Durante a sessão, libera imagens do Início em segundo plano e reduz as leituras de hardware e bateria, mantendo a frequência do FPS e dos atalhos.
- O Steam, o Playnite e os aplicativos personalizados usam a tela de jogo assim que ela é confirmada. Ao desconectar as telas da mesa, o Console Mode só aguarda enquanto essas telas estão ativas e verifica novamente a tela principal.
- A restauração consulta o modo e a posição de imediato e aguarda quando o Windows ainda está aplicando as mudanças. A extensão global é evitada quando poderia ativar uma tela alheia à sessão.
- As resoluções em cache acompanham a identidade de cada tela quando o Windows muda a numeração. A atualização formata os modos disponíveis uma única vez e dispensa os rótulos ao ligar a TV.
- A TV em espera e o modo salvo continuam selecionados quando o Windows deixa de listar a tela. A sessão pode ligar a TV salva sem trocá-la por um monitor da mesa. Só telas ativas e identificadas sem ambiguidade são ocultadas.
- Atualize configurações e dispositivos na seção Tela de jogo fora de uma sessão. O Console Mode verifica edições externas antes de salvar, limita os arquivos de configuração a 8 MiB e mantém a área de trabalho se não conseguir salvar as configurações da sessão.
- Abra o menu da sessão pela bandeja ou diretamente por `consolemode://menu` após a configuração inicial. Os pedidos recebidos ao iniciar aguardam a recuperação e o carregamento das configurações. Parar tem prioridade sobre iniciar.
- Novo guia em polonês sobre a primeira sessão na TV, pareamento da Samsung, perfis de jogos, recuperação da área de trabalho e controle local.
- Os blocos personalizados mostram o nome do arquivo de imediato e leem a descrição junto com o ícone enquanto o Início está ativo. Navegar e mudar configurações deixa de consultar os metadados dos executáveis. Um arquivo ausente ainda impede o início antes de alterar a área de trabalho.
- A inicialização lê as configurações uma vez para o idioma, a abertura e a lista de aplicativos. A detecção do Playnite e do RTSS ocorre em segundo plano ao carregar. Atualizar mantém o bloco personalizado escolhido e procura os aplicativos disponíveis.
- As imagens dos iniciadores aguardam a ativação da janela inicial. Blocos repetidos compartilham a imagem, no máximo dois ícones são lidos ao mesmo tempo e o redimensionamento aguarda a janela estabilizar.
- As abas da tela inicial ficam abaixo da barra de título em escalas altas. As dicas do controle podem ocupar outra linha e um aviso de atualização não encobre mais mensagens de recuperação. Telas descarregadas deixam de observar a escala.
- Os ícones dos iniciadores na tela inicial reutilizam pequenos buffers ao mudar de tamanho, reduzindo as alocações ao redimensionar a janela ou trocar para a TV.
- Os perfis por jogo também funcionam com o campo Processo a acompanhar de um aplicativo personalizado, inclusive para jogos abertos pelo Epic Games Launcher. A Steam tem prioridade e jogos em pastas diferentes têm perfis separados.
- Os aplicativos personalizados agora usam um único identificador de processo durante a partida, limitam as buscas pelo programa aberto pelo launcher e verificam a janela antes de movê-la. Em caso de dúvida, ainda é possível encerrar pelo menu ou pela bandeja.
- O fundo com capas da Steam para de consultar os arquivos ao preencher as 48 posições. Arquivos de biblioteca ausentes ou grandes demais não impedem a busca em outras bibliotecas ou no cache de capas.
- A linha de perfil acompanha a troca de jogo com o menu aberto. Salvar ou excluir um perfil confere o jogo atual e só altera a lista depois de gravar o arquivo de configurações.
- O menu da sessão carrega os modos de vídeo e as saídas de áudio em segundo plano. Ele confere o dispositivo antes de alterar o ajuste, descarta opções antigas e avisa quando o dispositivo ou a janela não está mais disponível.
- O seletor de janelas confere o processo antes de alternar ou fechar, cancela o fechamento se o título mudar e deixa de carregar ícones pendentes ao sair do menu. Os novos registros omitem títulos de janelas e o diagnóstico filtra os registros antigos.
- Perfis de jogo restauram apenas os próprios ajustes. As funções de áudio separadas do Windows e o limite global anterior do RTSS podem ser recuperados ao sair do jogo. HDR indisponível deixou de ser salvo como desligado.
- Ao abrir, o menu do jogo lê o volume e o estado de mudo do Windows. Ajustes rápidos mantêm a ordem e usam a saída original mesmo quando há dispositivos com o mesmo nome.
- O Windows agora testa o modo da tela de jogo antes da troca. Se a resolução ou a taxa ficar diferente da solicitada após o HDR, o início restaura a mesa sem memorizar um modo não verificado. Mudar a resolução fora de uma sessão preserva a tela principal.
- Ao iniciar, o aplicativo confere a tela principal de fato e evita a espera fixa de 900 ms. Uma TV que aparece tarde é ativada pela identidade sem reconectar outras saídas inativas.
- A cópia da área de trabalho agora é feita antes de acordar a TV. Uma falha de conexão com a Samsung desfaz as mudanças de HDMI sem fechar uma janela do Big Picture aberta antes da tentativa.
- A confirmação, o botão Voltar e o foco do controle acompanham o painel em primeiro plano, inclusive na configuração e na recuperação da área de trabalho. O seletor durante o jogo bloqueia ações de fechar janela e silenciar por trás dele.
- O relógio da tela inicial e o tour pausam em segundo plano. No menu da sessão, o relógio e o tempo de jogo são atualizados na virada do minuto exibido.
- A consulta de bateria agora pausa quando o aplicativo está ocioso na bandeja. Os alertas continuam durante a sessão. O teste do controle pausa em segundo plano e o menu da sessão atualiza os ícones dos botões ao trocar de controle.
- A leitura do botão central agora reutiliza os buffers de entrada e só copia os dados de diagnóstico quando o teste do controle solicita.
- As leituras de controles Sony, botão central e bateria Bluetooth compartilham a detecção HID. Reconectar um controle atualiza seus dados e a finalização atrasada de uma leitura não remove o estado da nova conexão.
- Os quatro atalhos do controle compartilham uma leitura de botões a cada 100 ms. O mesmo controle precisa completar o tempo de pressão, mesmo quando outro aperta os mesmos botões.
- Ao mudar o contador de FPS rapidamente, a última escolha prevalece. Encerrar a sessão cancela as atualizações pendentes e limpa o espaço no RTSS após a última escrita em andamento.
- A sobreposição de FPS agora consulta apenas as fontes de hardware necessárias para o estilo escolhido. Ela reutiliza os buffers de contadores do Windows e aceita amostras novas e inalteradas.
- A leitura da GPU agrupa os contadores por identificadores numéricos de adaptador e motor. Contadores inválidos não interrompem mais a atualização da sobreposição. Nas GPUs sem nó 3D, o relógio vem do motor mais ocupado.
- O log de inicialização omite os argumentos da linha de comando. O diagnóstico copiado também oculta parâmetros antigos, mais campos de pareamento e credenciais entre aspas.
- Ao reduzir arquivos de log grandes, o aplicativo preserva as últimas linhas completas. A coleta de diagnóstico agora lê apenas o trecho final do arquivo.
- Uma saída HDMI escolhida continua selecionada mesmo com a TV desligada. A troca automática detecta saídas que aparecem durante o despertar, tenta de novo após falhas temporárias e para de consultar após a troca.
- A restauração de áudio salva separadamente as saídas de console, multimídia e comunicações antes de acordar a TV. Os dispositivos originais são conferidos mesmo quando há nomes repetidos.
- O rastreio da Steam confere o processo dono da janela antes de movê-la. A busca por outra janela do Playnite fica menos frequente quando um jogo oculta a janela original.
- As consultas ao Steam, Playnite, Xbox, RTSS e ControlFS liberam os objetos de processo mesmo com retorno antecipado. Se o cliente Steam já está ativo, não é feita outra consulta de processos só para confirmar a presença do Steam.
- Ao acordar uma TV Samsung, uma falha temporária de conexão leva a outra leitura do estado de energia dentro do prazo existente. O app envia o comando de ligar no máximo uma vez e espera a confirmação antes de ler o HDMI.
- A autorização da Samsung é gravada de forma atômica e a migração de autorizações antigas só ocorre após a confirmação da entrada pela TV. Uma recusa não apaga autorizações de endereços IP anteriores. A gravação das chaves ADB também preserva a chave anterior em caso de falha de E/S.
- Após acordar a TV Samsung, o app tenta o endereço salvo mais uma vez, recusa identificações ambíguas e lê o HDMI de uma única tela Samsung selecionada. A escolha da TV salva o IP, o MAC e o identificador juntos.
- Cada atualização ou instalador de complemento usa uma pasta própria. Downloads incompletos ou grandes demais são rejeitados antes da instalação, o progresso chega a 100% após a verificação e a atualização portátil passa os caminhos separadamente para lidar com caracteres especiais.
- A atualização escolhe o instalador ou pacote portátil exato para o processador. Console Mode, ControlFS e JoyChromium exigem repositório, tag, nome de arquivo e dados SHA-256 compatíveis antes de oferecer um executável.
- A API de controle local limita o tamanho das mensagens, o tempo de leitura e os clientes simultâneos. Os comandos `start` e `stop` aguardam a ação na interface sem reler o arquivo de ajustes. A resposta pode incluir `restorePending` após uma volta incompleta à mesa.
- Se a restauração da mesa não for confirmada, a TV permanece na entrada atual e o app guarda a sessão para uma nova tentativa pela bandeja. Após trocar o equipamento, é possível arquivar o backup pela janela principal. O reposicionamento atrasado dos ícones para ao começar outra sessão.
- A restauração agora confere a identidade dos monitores após cada mudança e verifica resolução, taxa de atualização e rotação. Se o backup tem um identificador, o número antigo de uma tela desconectada não seleciona um aparelho diferente.
- O backup da mesa agora usa uma única leitura atual das telas. A troca é cancelada se faltar o monitor principal ou o modo de uma tela ativa. A espera pela TV dispensa a lista de resoluções e evita reaplicar o modo quando já está correto no principal.
- Coordenar o início, os ajustes do menu, os perfis por jogo e a restauração. Pedidos repetidos de saída aguardam a mesma restauração, inclusive ao sair pela bandeja.
- Registrar alterações de HDR antes de aplicá-las na sessão. Ao sair ou reabrir, restaurar o HDR apenas na mesma tela e manter uma cópia pendente se ela estiver desconectada ou for ambígua.
- Restaurar a opção de VRR do Windows após uma queda, inclusive quando a opção não existia. Preservar alterações nas outras preferências do DirectX e evitar valores ambíguos.
- Validar o formato da memória compartilhada do RTSS antes de acessar o contador. Reduzir as consultas quando o Afterburner estiver ausente e eliminar alocações a cada leitura.
- Guardar o limite de FPS e o estado do limitador do RTSS até confirmar os dois, inclusive após alteração parcial ou reinício. Avisar quando a restauração falhar e permitir nova tentativa pela bandeja.
- Respeitar o tempo limite dos processos auxiliares mesmo durante a leitura da saída, limitar diagnósticos e consultar o despertar pelo controle de forma assíncrona com o PowerShell do sistema.
- Gravar configurações e cópias da sessão em arquivos temporários antes da troca. Carregar a cópia anterior quando o JSON estiver danificado, avisar antes de jogar e preservar o arquivo original ao salvar. Evitar gravações repetidas.
- Reverter o novo ajuste das telas se a confirmação não abrir, a tela de jogo desaparecer ou a interface parar de responder.
- Adicionar README em polonês sobre configuração da Samsung, navegação pelo controle, instalação e compilação, com links nas outras traduções do README.
- Reutilizar buffers de leitura do controle e do mouse, remover cópias de estados dos atalhos HID, compartilhar a enumeração de modos de tela e agrupar as gravações do cache opcional. Adiar a consulta de despertar pelo controle e o fundo até abrir a interface correspondente, agrupando solicitações simultâneas.
- Isola os caches de compilação portátil e do instalador e verifica o manifest WinUI embutido, evitando falhas ao abrir o portátil após uma compilação normal.
- Adiciona Verificar configuração na tela inicial para ler a tela atual, o modo escolhido, o HDMI Samsung detectado e o arquivo de vídeo do RDR2 antes de iniciar uma sessão.
- Mantém as combinações visíveis nos cartões da tela inicial, expõe nomes acessíveis e devolve o foco ao cartão selecionado após a edição.
- Mostra os atalhos configurados do controle na tela inicial, com acesso direto à edição e símbolos PlayStation/Xbox atualizados.
- Aceita configurações do RDR2 sem as dimensões da janela, preenche esses campos para a TV e restaura a seção de vídeo original ao voltar ao PC.

## [1.7.2-samsung.7]

### Novidades deste fork

- Instalador e EXE portátil x64 autossuficientes, com polonês em todo o aplicativo e instalador, assistente de primeira configuração e busca de atualizações neste fork.
- Busca de TVs Samsung Tizen, pareamento criptografado, recuperação após mudança de IP, confirmação de energia ligada e seleção explícita do HDMI do PC antes de mudar as telas do Windows.
- Menu do Console Mode na TV controlado pelo pad. PS/Xbox abre o menu; Voltar ao jogo ou B/○/Esc na raiz devolve o foco sem encerrar a sessão. A recriação da janela do jogo é tratada conferindo a identidade do processo original.
- Sincronização opcional do tamanho da imagem e taxa de atualização do RDR2 antes de abrir o iniciador, preservando sua configuração de vídeo do monitor e restaurando-a ao voltar ao PC, ou depois que o jogo fechar quando for necessário aguardar.
- Modo silencioso do Windows depois de preparar e confirmar a tela de jogo, com restauração do perfil anterior e recuperação de sessões interrompidas. Um perfil diferente escolhido manualmente durante a sessão é preservado.
- Opções independentes e desmarcadas no instalador para ocultar perguntas do firewall em redes privadas/públicas e desativar o UAC em todo o Windows. Só as escolhas explícitas pedem uma autorização conjunta de administrador; reinstalações não repetem escolhas anteriores e atualizações silenciosas sempre as ignoram.
- O atualizador do fork aceita os identificadores das versões de teste Samsung. Versões antigas que filtram esses identificadores precisam receber esta release por instalação manual uma vez.

### Notas de instalação e compatibilidade

- Desativar o UAC reduz a proteção do sistema e a mudança dessa opção exige reinicialização manual do Windows. O instalador nunca força uma reinicialização; desinstalar o Console Mode não desfaz as opções globais do Windows selecionadas.
- Ocultar perguntas do firewall mantém a proteção e as regras existentes; não concede acesso de rede aos jogos. Alarmes do Windows ainda podem aparecer durante sessões silenciosas.
- Imagem e áudio seguem por HDMI; a rede local leva o controle da TV. A detecção direta da entrada HDMI e o despertar dependem da TV, firmware e conexão de vídeo. Confira os cenários manuais em `docs/TESTING.md` no seu setup; não é prometido suporte a todo modelo Samsung Tizen.

## [1.7.1]
### Novidades
- O controle de TVs Google TV e Android TV pela rede voltou. A sessão pode ligar a TV e trocar para a entrada do PC. Na volta, ela pode executar um comando para abrir a tela inicial ou outra entrada antes de entrar em espera. (#208, #213)
- A opção **Esconder os ícones da área de trabalho na sessão** oculta os ícones durante a sessão e restaura a visibilidade anterior ao voltar ao PC. (#214)
### Correções
- A escolha do iniciador fica marcada ao trocar de aba com o controle ou teclado. Use **A** (✕ no PlayStation) ou clique para mudar a seleção. (#218)
- **Entrar ao conectar um controle** volta a iniciar a sessão quando o controle é ligado e o app está na bandeja. (#218)
- O indicador de bateria dos controles Bluetooth usa o valor mostrado pelo Windows em Configurações → Bluetooth, quando disponível. (#225)
- Os nomes das categorias em Sistema aparecem por inteiro em alemão e francês. (#221)
- A tela de jogo reconhece 59,94 Hz como o modo de 60 Hz das TVs e aplica o modo de 59 Hz quando ele é escolhido explicitamente. (#212, #215)
### Mudanças
- O atalho para iniciar a sessão também reconhece botões centrais que seguem o padrão HID. **Testar controle** mostra o botão Guide, os códigos dos botões HID e as leituras de bateria por fonte. (#226, #227)
- **Receber versões de teste** passa a oferecer apenas betas. (#223)
### Limitação conhecida
- O botão central do Amazon Luna ainda pode falhar como atalho de início. O caso será retomado na 2.0. Enquanto isso, use **Select + Y** ou **Entrar ao conectar um controle**. (#217)

## [1.7.1-beta.4]
### Correções
- Controle: o botão central de controles de outras marcas (Amazon Luna, 8BitDo, Stadia…) passa a abrir o Console Mode como o botão Xbox, quando o controle declara esse botão do jeito padrão do HID. Antes só os botões Xbox e PS funcionavam, e esses controles precisavam de um atalho com dois botões (relatado pelo PLEXX-DE, issue #217). (#226)
- Bateria do controle: nos controles Bluetooth, o canto da tela mostra o mesmo valor das Configurações do Windows → Bluetooth. Alguns controles mandavam ao Windows um valor fixo pelo outro caminho (um Amazon Luna aparecia sempre com 10 % estando em 90 %; relatado pelo PLEXX-DE, issue #224). Os controles PlayStation continuam lendo a bateria pelo próprio controle. (#225)
### Mudanças
- **Receber versões de teste** agora traz só as betas. As versões alpha, como as da futura 2.0, são testes fechados e não chegam mais pela atualização do app, nem com a opção ligada. (#223)
- **Testar controle** mostra mais: o botão Xbox (Guide) quando ele chega, os botões de controles de outras marcas com o código HID de cada um, e a bateria que cada fonte informa e qual aparece na tela. Ajuda a resolver controles que não funcionam direito a partir do diagnóstico copiado. (#227)

## [1.7.1-beta.3]
### Correções
- Sistema: os nomes das categorias à esquerda não são mais cortados em alemão e francês. A coluna ficou mais larga, e um nome que ainda não couber passa para uma segunda linha (relatado pelo PLEXX-DE, issue #219). (#221)

## [1.7.1-beta.2]
### Correções
- Início: passar por um iniciador só aponta para ele; **A** (✕ no PlayStation) ou um clique marca o que abre. Antes o foco já trocava a escolha, e voltar de outra aba com LB/RB (ou Page Up/Page Down) deixava o foco na Steam e a escolhia no lugar da sua (relatado pelo PLEXX-DE, issue #217). (#218)
- **Entrar ao conectar um controle**: ligar o controle podia não começar a sessão e deixar um erro no log, porque a checagem lia a janela fora da thread da interface (visto no log da issue #217). (#218)

## [1.7.1-beta.1]
### Novidades
- O controle da TV (Google TV / Android TV pela rede) volta: a categoria **TV** reaparece na aba Sistema e a sessão volta a ligar a TV, trocar para a entrada do PC (inclusive com um **Comando de entrada** próprio) e, se escolhido, colocá-la em espera na volta. Quem já tinha configurado na 1.6 encontra tudo como deixou. (#208)
- TV: um **Comando ao voltar ao PC** opcional vai para a TV quando a mesa volta, antes da espera, para levá-la à tela inicial ou a outra entrada em vez de só desligar (pedido do PLEXX-DE, issue #209). (#213)
- **Esconder os ícones da área de trabalho na sessão** (Sistema, desligado por padrão): os ícones somem enquanto a sessão roda, para a TV ficar limpa como num console, e voltam ao voltar ao PC. Ícones que já estavam escondidos continuam assim, e se o app ou o PC cair no meio, a próxima abertura os mostra de novo (pedido do PLEXX-DE, issue #210). (#214)
### Correções
- Resolução da tela de jogo: uma TV que fica em @59 Hz quando se pede @60 (o "60 Hz" de TV, 59,94) conta como no modo pedido. Antes o Console Mode reaplicava o modo mais duas vezes no início de toda sessão, com a TV apagando a cada vez, e registrava que não tinha conseguido; o perfil por jogo também reaplicava. O log agora diz em que modo a tela ficou. (#212)

## [1.7.0]
### Novidades
- **Uma interface só, com cara de console**: o Console Mode passa a ter apenas a interface Console, que também funciona com mouse e teclado. O Início mostra seus iniciadores numa fileira, com os logos oficiais, sobre a arte dos seus jogos; a fonte é a Inter, o fundo padrão é a Aurora e a barra de título acompanha. Na primeira abertura, um tour guiado passa por tudo e avança sozinho. Quem prefere a interface antiga tem a **Legacy**, no fim desta lista. (#162, #164, #165, #169, #182, #184, #194)
- **Seus aplicativos no Início**: qualquer `.exe` (RetroArch, outro launcher…) vira um bloco pelo **+**, com o ícone e o nome do programa e argumentos opcionais; se ele for só um iniciador que abre o programa de verdade e fecha, a sessão passa a acompanhar esse programa. **☰** (OPTIONS no PlayStation) ou o botão direito do mouse no bloco tira o app do Início. (#161, #185, #198)
- **Perfis por jogo**: cada jogo da Steam lembra a própria resolução, HDR, limite de FPS e saída de áudio, salvos pelo menu da sessão com o jogo rodando. (#170)
- **Menu da sessão fora do modo console**: com o Console Mode aberto (mesmo só na bandeja), o atalho do menu abre o Menu da sessão sem iniciar nenhum launcher ou jogo, para usar o PC do sofá: janelas abertas, volume, tela, áudio, ControlFS, JoyChromium e o mouse pelo controle. Desliga em Sistema → Controle. (#185)
- **Atalho para a visão de tarefas**: um atalho do controle que faz o mesmo que Win + Tab, já ligado com **Select + X**. Com controle Xbox quem move a seleção é o Windows; com controle PlayStation, o Console Mode. (#188)
- **Navegador (JoyChromium)** no menu da sessão, logo abaixo do ControlFS: abre por cima do jogo, usa-se com o controle e se instala por ali mesmo se faltar. (#175, #181)
- **A mesa volta inteira**: os ícones da área de trabalho voltam ao lugar depois da sessão, o ponteiro do mouse sai do caminho quando o iniciador aparece e volta para onde estava, e se o app fechar ou o PC desligar no meio de uma sessão, a próxima abertura restaura telas, áudio e o resto. (#167, #177, #178)
- **Acordar o PC pelo controle**: Sistema → Controle mostra se o adaptador sem fio Xbox, o Bluetooth ou o controle no cabo podem acordar o PC da suspensão e, em **Ativar**, liga isso para eles. Junto com **Entrar ao conectar um controle**, o botão central acorda o PC direto no modo console. (#168)
- **Abertura e sons**: ao abrir, o logo do Console Mode "liga" com um som de entrada (de vez em quando, de surpresa, vem uma abertura inspirada no Xbox 360 ou no PS4); mover, confirmar, voltar e trocar de aba têm sons novos. Sistema → App escolhe o estilo e desliga a abertura ou os sons. (#183, #184)
- **Escala de console**: a interface e o Menu da sessão ocupam sempre a mesma proporção da tela, com o Windows em 100 %, 150 % ou 200 % e em 1080p, 1440p ou 4K. (#185)
- Avisos na tela de jogo entram deslizando pela direita, mostram quanto tempo falta e saem pelo mesmo lado; as listas de opções esmaecem nas bordas quando há mais itens e mostram onde você está. (#185)
- Bateria do controle no menu da sessão e na barra de cima, e um relatório de diagnóstico para copiar em Sistema. (#159, #160)
- O aviso de atualização mostra o destaque da versão no idioma do app, quando há changelog nele. (#158)
- **Console Mode Legacy**, para quem prefere a interface antiga: na mesma release, `ConsoleModeLegacy-Setup-x64.exe` e `ConsoleModeLegacy-Portable-x64.exe` são o Console Mode 1.6.2 como era, com as interfaces Desktop e Console e o controle da TV. Abre com os ajustes que você já tem e guarda os que só esta versão usa, então dá para ir e voltar sem perder nada. Está congelada: sem novas funções, sem correções, e nunca oferece atualização. Para voltar, instale a versão atual por cima. (#200, #202)
### Mudanças
- Início: clicar num iniciador (ou apertar A nele) só escolhe o que vai abrir; quem começa é **Jogar agora**. (#193)
- A interface Desktop sai do app: tudo o que ela fazia está na aba Sistema. Ela continua na **Legacy**. (#184)
- Controle da TV (Google TV / Android TV pela rede) fica fora da 1.7: a categoria **TV** some da aba Sistema e a sessão não liga mais a TV nem a coloca em espera. Os ajustes de quem já configurou ficam guardados, e na **Legacy** ele continua funcionando. (#195)
### Correções
- Playnite: abrir um jogo não encerra mais a sessão quando o Playnite esconde a própria janela ("Minimizar após iniciar o jogo", que o tema Selene liga). (#191)
- Telas: quando o Windows troca o nome das telas no meio da sessão, a resolução escolhida vai para a TV e a volta ao PC liga e desliga as telas certas. (#191)
- Sistema e Sessão: depois de escolher uma opção numa lista, ou de fechá-la com B, o foco fica na mesma linha. (#196)
- Saída de áudio **A que aparecer ao conectar**: funciona também quando a saída da TV já estava ligada antes da sessão. (#180)
- Controles: um analógico que aparece fora do centro desde o início não deixa mais o menu "subindo sozinho". (#180)
- Ajustes: o `config.json` guarda de volta os ajustes que esta versão não conhece em vez de descartá-los ao salvar; é o que deixa trocar entre esta versão e a Legacy sem perder nada dos dois lados. (#201)

## [1.7.0-beta.4]
### Novidades
- Início: os aplicativos que você adicionou pelo **+** saem da Início pelo próprio bloco. Com o foco nele, **☰** (OPTIONS no PlayStation) ou o botão direito do mouse abre um menu com **Remover da Início**. Antes só dava para tirar pela aba Sistema. Steam, Playnite e modo Xbox não têm esse menu, e no resto da Início o **☰** continua começando a jogar. (#198)

## [1.7.0-beta.3]
### Mudanças
- Início: clicar num iniciador (ou apertar A nele) só escolhe o que vai abrir; quem começa é **Jogar agora**. Antes o clique já entrava no modo console, e escolher parecia abrir sozinho. No controle e no teclado, o foco desce para **Jogar agora** depois da escolha, então um segundo A joga. (#193)
- Tour guiado: cada parada avança sozinha depois do tempo de ler o texto (de 7 a 16 s), com uma barra embaixo do cartão mostrando quanto falta, e a última fecha o tour. Ninguém fica preso numa parada se o controle não responder (houve relato com controle de PS5). **A** avança na hora e **B** pula, como antes. (#194)
- Controle da TV (Google TV / Android TV pela rede) sai da 1.7: a categoria **TV** some da aba Sistema e a sessão não liga mais a TV nem a coloca em espera na volta. Os ajustes de quem já configurou ficam guardados para quando ele voltar. (#195)
### Correções
- Sistema e Sessão: escolher uma opção numa lista (resolução, saída de áudio, como desligar as outras telas...) ou fechá-la com B deixa o foco na mesma linha. Antes ele voltava para a categoria ou para a primeira tela, e era preciso descer tudo de novo. (#196)

## [1.7.0-beta.2]
### Correções
- Playnite: abrir um jogo não encerra mais a sessão. Com "Minimizar após iniciar o jogo" ligado (o tema Selene liga), o Playnite esconde a janela enquanto o jogo roda, e depois de 20 s o Console Mode achava que ele tinha fechado e devolvia as telas da mesa no meio do jogo. Agora a sessão segue até o Playnite fechar de verdade. (#191)
- Telas: quando o Windows troca o nome das telas no meio da sessão (a TV entra como `DISPLAY3` e sai como `DISPLAY1`), a resolução escolhida vai para a TV e a volta ao PC liga e desliga as telas certas; antes, ele podia desligar um monitor da mesa achando que era a TV. A volta também não perde mais 10 s tentando desligar a TV enquanto ela ainda é a tela principal. (#191)

## [1.7.0-beta.1]
### Novidades
- **Atalho para a visão de tarefas**: um atalho do controle que faz o mesmo que Win + Tab, abrindo a visão de tarefas do Windows com todas as janelas, numa sessão ou fora dela. Com ela aberta, o direcional ou o analógico escolhe a janela, A abre e B fecha: com controle Xbox quem faz isso é o próprio Windows, e com controle PlayStation é o Console Mode (opção **Navegar na visão de tarefas com controle PlayStation**, ligada por padrão). Já vem ligado com **Select + X** (troque ou desligue em Sistema → Controle; o botão Xbox sozinho, segurado, também serve). Nas três primeiras vezes, um aviso desliza no canto mostrando os botões e a visão abre logo depois, já que nada aparece por cima dela. (#188)
### Correções
- Tour guiado: os botões **Pular tutorial** e **Voltar** não cortam mais a parte de baixo das letras e ficam da mesma altura que **Próximo**. (#187)

## [1.7.0-alpha.3]
### Novidades
- **Uma interface só, com tour guiado**: o Console Mode passa a ter apenas a interface Console, que também funciona com mouse e teclado (clique nas abas, Page Up / Page Down, Enter e Esc). A interface Desktop e a opção Interface saíram; o que só existia nela foi para a aba Sistema: o contador de FPS (estilo, tamanho, posição, cor e itens), os argumentos e o processo a acompanhar do aplicativo personalizado, o relatório de diagnóstico e a versão do app. Embaixo da lista, a aba Sistema mostra o que faz o ajuste em foco. Na aba Sessão, as telas voltam a aparecer como nas configurações de vídeo do Windows: cada uma onde fica na mesa e na proporção real (um monitor em pé aparece em pé), e as desligadas tracejadas. Na primeira vez que você abre, um tour destaca as abas, os iniciadores, o botão de jogar, as telas, os ajustes rápidos, as configurações e os atalhos do controle (A avança, B pula); para ver de novo, Sistema → App → Tutorial. (#184)
- Os ícones da área de trabalho voltam ao lugar depois da sessão: trocar a tela principal podia fazer o Windows embaralhá-los. O Console Mode salva a posição antes de mexer nas telas e os recoloca alguns segundos depois de restaurar a mesa. Liga e desliga em Ajustes → **Devolver os ícones da área de trabalho ao lugar** (ligado por padrão); não faz nada com **Organizar ícones automaticamente** ligado. (#167)
- **Acordar o PC pelo controle**: em Ajustes (e na aba Sistema → Controle do modo Console), o Console Mode mostra se o adaptador sem fio Xbox, o Bluetooth ou o controle no cabo podem acordar o PC da suspensão e, em **Ativar**, liga isso para eles (o Windows pede permissão de administrador). Junto com **Entrar ao conectar um controle**, apertar o botão central do controle acorda o PC direto no modo console. Não funciona com o PC desligado ou em hibernação. (#168)
- Interface Console: os blocos do Início mostram os logos oficiais da Steam, do Playnite e do Xbox, lidos dos apps instalados, e o Aplicativo personalizado mostra o ícone do seu `.exe`. Sem o app instalado, o bloco mantém o ícone genérico. (#169)
- **Perfis por jogo**: cada jogo da Steam pode ter sua própria resolução, HDR, limite de FPS e saída de áudio. Com o jogo rodando, abra o menu da sessão e escolha **Perfil do jogo → Salvar os ajustes atuais**; da próxima vez que ele abrir no modo console, o perfil é aplicado sozinho e desfeito quando o jogo fecha. Vale também para jogos da Steam abertos pelo Playnite ou pelo app Xbox. Os perfis ficam em Ajustes → **Perfis por jogo**, onde dá para apagá-los. (#170)
- **Navegador (JoyChromium)** no menu da sessão, fixo logo abaixo do ControlFS e funcionando do mesmo jeito: o [JoyChromium](https://github.com/lippdev/joychromium) (o navegador para a TV que se usa com o controle) abre em tela cheia por cima do jogo e, se não estiver instalado, o primeiro clique baixa a versão mais recente, confere o SHA-256 e instala. Voltar ao PC com ele aberto o tira da tela cheia e o deixa como janela, sem perder as abas. (#175, #181)
- **Tirar o ponteiro do mouse do caminho** (issue #172): quando o iniciador aparece na TV, o ponteiro vai para o canto inferior direito da tela de jogo (duas vezes, porque a Steam o recentraliza ao abrir) e, ao voltar ao PC, volta para onde estava. Ligado por padrão; desligue em Ajustes ou em Sistema → Ao entrar no modo console. Baseado na versão de @JarJarShinks no #173. (#177)
- Barra de título redesenhada: na interface Console, o fundo vai até a borda de cima da janela (sem a faixa cinza) e os botões de minimizar, maximizar e fechar ficam brancos, com o mesmo realce suave dos botões da interface; na interface Desktop, o ícone e o nome ficam maiores e os botões ocupam a altura toda da barra. (#182)
- Interface Console: sons novos. Mover, confirmar e voltar usam sons de vidro e de "minimizar" do pacote Interface Sounds da Kenney (CC0), e trocar de aba (LB / RB) ganhou um som próprio, um tique de cristal gerado pelo script de sons do tema Selene (MIT). Os sons tocam só com o controle (e o teclado): clicar com o mouse, na interface Console ou no menu da sessão, não faz mais som. (#183)
- **Abertura**: ao abrir, o logo do Console Mode "liga" no escuro: a luz de energia da base acende e pulsa, a tela se desenha e acende verde, o >_ é digitado com o cursor piscando e o nome aparece, com um som de entrada, enquanto o app carrega (uns 3 s); depois passa para a interface com um fade. Qualquer botão, clique ou tecla pula. A abertura oficial é a do Console Mode, mas de vez em quando (cerca de 1 em cada 8) o app abre de surpresa com uma inspirada no Xbox 360 (faixas verdes girando até um orbe de luz) ou no PS4 (ondas de luz sobre o azul), cada uma com o som de inicialização do console. Em Sistema → App dá para escolher o **estilo da abertura** (escolher qualquer um, até o do Console Mode, fixa o estilo e acaba com as surpresas), ver a abertura na hora, escolher **Nenhuma** para o app abrir direto, sem abertura, ou desligar só o som. Não aparece quando o app inicia escondido (com o Windows ou pela bandeja). (#184)
- Avisos na tela de jogo (como abrir o menu da sessão, bateria fraca): entram deslizando da borda direita da tela, ficam com uma barrinha que mostra quanto tempo falta e saem deslizando pelo mesmo lado; o tamanho acompanha a tela, como o resto da interface. (#185)
- **Menu da sessão fora do modo console**: com o Console Mode aberto (mesmo só na bandeja), o atalho do menu abre o Menu da sessão sem iniciar nenhum launcher ou jogo, para usar o PC do sofá: janelas abertas, volume, tela, áudio, HDR, ControlFS, JoyChromium e, agora também fora da sessão, esconder o cursor e controlar o mouse com o controle. Deixou de ser uma prévia; desliga em Sistema → Controle → **Menu da sessão fora do modo console** (ligado por padrão). (#185)
- Escala de console: a interface e o Menu da sessão são desenhados para uma tela de 1080 de altura e ocupam sempre a mesma proporção da tela, como num console. Com o Windows em 125 %, 150 % ou 200 %, ou numa TV 4K, ficam com a mesma cara que num monitor 1080p em 100 %, sem nada grande demais ou cortado. (#185)
- Início: os ícones dos apps nos tiles (Steam, Playnite, Xbox, apps personalizados) não ficam mais serrilhados; o Console Mode reduz cada ícone ao tamanho exato da tela, com bordas suaves, inclusive em telas com escala de 125 % ou 150 % e no tile com foco. (#185)
- Sistema e menu da sessão: a lista de opções esmaece no fundo nas bordas de cima e de baixo quando há mais itens para aquele lado, em vez de terminar cortada, e uma barra fina à direita mostra onde você está na lista quando ela é maior que a tela. Ao abrir a aba ou trocar de categoria, a borda já aparece esmaecida, sem mostrar o corte antes. (#185)
- Sistema → Outros apps do desenvolvedor agora mostra o ControlFS (alpha), o Tako Launcher (alpha fechado) e o JoyChromium (beta) em cards, como os jogos de um console: a arte do app em cima, o nome, a fase e uma linha sobre o que é; o WakeOn e o Next Boost saíram da lista. (#185)
- **Vários aplicativos personalizados**: cada `.exe` que você adicionar vira um bloco no Início, com o ícone e o nome do programa; o bloco **+ Adicionar app** no fim da fileira (ou Sistema → Ao entrar no modo console → Adicionar aplicativo personalizado) escolhe o arquivo. Em Sistema dá para trocar o `.exe`, os argumentos e o processo a acompanhar do app selecionado, ou removê-lo. O app personalizado que você já tinha vira o primeiro da lista. (#185)
- Aplicativo personalizado: quando o `.exe` aberto é só um iniciador que abre o programa de verdade e fecha (comum em emuladores e lançadores), o Console Mode passa a acompanhar sozinho o programa que ele abriu, leva a janela dele para a tela de jogo e encerra a sessão quando ele fecha. Não é mais preciso preencher **Processo a acompanhar** nesses casos; quem preencher continua mandando. (#185)
### Correções
- Aplicativo personalizado: o Console Mode leva para a tela de jogo só a maior janela do programa, em vez de todas as que o Windows aponta como principal; uma dica de ferramenta não é mais esticada sobre a TV. (#175)
- Se o app fechar ou o PC desligar no meio de uma sessão, a próxima abertura do Console Mode restaura tudo o que a sessão mudou (telas, áudio, RTSS, ícones da área de trabalho e ponteiro) e avisa. Antes, as telas ficavam como a sessão deixou até você arrumar à mão. (#178)
- Saída de áudio **A que aparecer ao conectar**: quando a saída da própria TV já estava ligada antes da sessão (e por isso nunca "aparecia"), o áudio ficava na mesa; agora, se nenhuma saída nova surgir em uns 10 s, o Console Mode usa a saída da tela de jogo que já estava ativa. Uma soundbar ou receiver que acorde depois continua tendo prioridade. (issue #149, #180)
- Controles: um analógico que aparece fora do centro desde o início (um eixo que não é analógico de verdade, ou uma leitura errada) não deixa mais o menu "subindo sozinho". O analógico só passa a valer depois de ser visto no centro; o direcional e os botões continuam funcionando. (issue #149, #180)
- Interface Console, aba Sessão: as legendas dos ajustes rápidos quebram em duas linhas em vez de serem cortadas com reticências ("Resolución y frecuencia…" em espanhol, por exemplo). (#180)

## [1.7.0-alpha.2]
### Novidades
- Interface Console: plano de fundo novo por padrão, a **Aurora**, com brilhos suaves verde e azul e linhas finas em arco sobre um azul bem escuro. As capas da Steam continuam disponíveis em Sistema → Plano de fundo → Capas da Steam (quem usava o fundo padrão passa a ver a Aurora). (#165)

### Correções
- Configurações do modo Console: a lista de opções da aba Sistema não passa mais da borda direita da tela e começa logo ao lado das categorias, e o fundo escurece nessa aba para as linhas ficarem legíveis sobre qualquer capa ou imagem. Clicar com o mouse numa categoria agora sempre a abre; antes, depois de entrar nas opções, o clique voltava para a categoria anterior. (#165)
- Configurações do modo Console: botões das categorias e opções sem o cinza e o texto apagado do estilo padrão; passar o mouse e clicar agora têm transição suave, e a categoria escolhida acende com animação. (#165)

## [1.7.0-alpha.1]
### Novidades
- Interface Console com cara de console de mesa: o Início mostra os iniciadores numa fileira no topo, sobre a arte dos seus jogos (Jogar agora em formato de pílula logo abaixo, com a tela, o áudio, a resolução e o HDR numa linha só), as abas ficam à esquerda e a aba Sistema virou uma lista de categorias à esquerda com só as opções daquela categoria à direita. Blocos sem borda fina, cantos mais arredondados e menos repetição: o resumo do setup saiu do Início (está na Sessão). (#162)
- Interface Console: fonte nova, a Inter (embutida no app), com o título e o Jogar agora em negrito, mais legível de longe na TV. No Início, andar pela fileira de iniciadores já escolhe o que abre, como no PS5: o escolhido ganha um selo ✓ e uma barra verde, os outros ficam mais apagados, e A no bloco abre direto. (#164)
- Modo **Aplicativo personalizado**: em Ajustes → Ao entrar no modo console, escolha qualquer `.exe` (RetroArch, outro launcher…) com argumentos opcionais. O Console Mode prepara a TV, abre o app na tela de jogo e restaura a mesa sozinho quando ele fecha. Para launchers que só abrem outro programa e fecham, informe em **Processo a acompanhar** o nome do processo do programa de verdade. Se ele nunca aparecer, a sessão continua até você encerrá-la (segurar Start + Select). (#161)
- Bateria do controle: o cabeçalho do menu da sessão e a barra de cima da interface Console (ao lado do relógio) mostram o nível da bateria do controle, com o ícone de carregando quando ele está no cabo. Funciona com controles Xbox sem fio, DualSense e DualShock 4 (por USB e Bluetooth); quando o Windows só dá um nível aproximado, o número vem com "~". Com vários controles, aparece o mais descarregado, e controles com fio sem bateria não mostram nada. Durante a sessão, um aviso no canto da TV avisa quando a bateria chega a 15 % e de novo a 5 %, sem repetir. (#160)
- Diagnóstico em Ajustes: um card novo mostra, só para leitura, a versão e o canal do app, o Windows, as telas (resolução, HDR, qual é a de jogo e quais são ocultadas), as saídas de áudio, os controles conectados, se Steam, Playnite, RTSS e ControlFS foram encontrados e o fim do log. **Copiar relatório** copia tudo em texto para colar numa issue, sem o seu nome de usuário nos caminhos e sem chaves. (#159)
- Aviso de atualização em português: o destaque da nova versão aparece no idioma do app quando há um changelog nele (hoje, português); os outros idiomas continuam vendo o destaque em inglês. Vale a partir das atualizações publicadas depois desta versão. (#158)

## [1.6.2]
### Novidades
- Minimizar para a bandeja: com a nova opção em Ajustes (também na interface Console, em Sistema), minimizar a janela tira o Console Mode da barra de tarefas e deixa só o ícone nos ícones ocultos; um clique no ícone abre de novo. Vem desligada. (#150)
- Interface em alemão (Deutsch), traduzida por [u/Skinner99](https://www.reddit.com/user/Skinner99/) no Reddit, e em francês (Français) e russo (Русский). Quem usa o Windows num desses idiomas já abre o app nele, e o instalador também oferece as opções. (#151)

## [1.6.1]
### Novidades
- Tour guiado do menu da sessão: na primeira vez que o menu abre, ele oferece um tour opcional que destaca cada opção e explica o que ela faz, incluindo a diferença entre **Voltar ao PC** (restaura a mesa e o app fica na bandeja) e **Sair do Console Mode** (restaura e fecha o app). Para ver de novo, aperte Y (△) ou F1 no menu, ou use Ajustes → Tour do menu da sessão. (#144)
- Contador de FPS repaginado: os números ficam num card escuro e arredondado (dá para desligar) em três tamanhos, Pequeno, Médio e Grande. Dá para escolher o canto da tela onde ele aparece (ou deixar a posição do RTSS) e ajustar tudo pelo próprio menu da sessão: A em "Contador de FPS" abre a lista com estilo, tamanho, posição, fundo, cor e, no Personalizado, os itens. Novos estilos: Apenas FPS, Compacto (FPS e uso de CPU, GPU e RAM numa linha) e Detalhado (FPS, tempo de quadro e API, mais clock da CPU, clock e temperatura da GPU, VRAM e RAM). No Personalizado, os itens do PC também podem ser escolhidos um a um. Os dados vêm do Windows e do driver de vídeo, sem instalar nada; quem já usava "Compacto" continua vendo só o FPS. (#146)
- Cursor do mouse fora do caminho: a linha "Ocultar o cursor do mouse" do menu da sessão esconde o cursor (útil em emuladores que deixam o cursor no meio da TV) até você desligá-la ou voltar ao PC; nada acontece sozinho. E, para jogos e emuladores cujos menus não aceitam o controle, a linha "Controlar o mouse com o controle" do menu da sessão faz o analógico esquerdo mover o cursor, o direito rolar, A clicar, A duas vezes clicar com o botão direito e A segurado arrastar. Vale até o fim da sessão. (#145)

### Mudanças
- O menu da sessão não mostra mais a linha "Gravar os últimos 30 s · em breve", que nunca funcionou. (#147)

### Atualizando da 1.6.0
- O app mostra o aviso: clique em **Atualizar agora**. As configurações são mantidas; quem usava o contador "Compacto" continua vendo só o FPS (agora com o nome "Apenas FPS").

## [1.6.0]
### Novidades
- Interface Console redesenhada, com cara de console: barra no topo com três abas (Início, Sessão e Sistema) que você troca com LB/RB (L1/R1 no PlayStation), blocos das telas que mostram o que vai acontecer com cada monitor, ajustes rápidos com ícones e foco que cresce ao passar. Início traz o banner com Jogar agora e um resumo do setup atual (tela de jogo, áudio, iniciador e HDR/VRR). (#117)
- Menu da sessão redesenhado como o overlay do Steam (Shift+Tab): cobre a tela inteira, o jogo escurece e desfoca por trás, um painel lateral reúne as opções (volume com medidor, resolução, áudio, FPS, HDR) e no meio ficam as **janelas abertas**, um Alt+Tab interno: o direcional escolhe, A traz a janela para a frente, X a fecha (com confirmação) e B volta ao jogo. Os cartões mostram o ícone de cada programa. Fora da sessão ele abre como prévia. (#120, #127, #133, #135)
- Explorador de arquivos no menu da sessão: a linha "Explorador de arquivos (ControlFS)" abre o ControlFS, o gerenciador de arquivos de código aberto da equipe, feito para o controle, em tela cheia na tela da sessão. Se ele não estiver instalado, A baixa e instala ali mesmo, com o instalador conferido (SHA-256) antes de rodar. (#122, #136, #137)
- Contador de FPS sobre o jogo, pelo RivaTuner (RTSS): escolha em Ajustes ou alterne com A na linha "Contador de FPS" do menu da sessão. Estilos: Afterburner (padrão; não mexe em nada), Desligado, Compacto (só o FPS), Detalhado (API, FPS e tempo de quadro) e Personalizado, em que você escolhe os itens, se ficam numa linha só e a cor dos números. Fora de "Afterburner", o OSD do MSI Afterburner fica escondido durante a sessão e volta sozinho ao voltar ao PC. (#138, #139)
- Atalhos do controle à sua escolha: o botão que abre o Console Mode, o do menu da sessão e o de voltar ao PC são configuráveis em Ajustes (segure os botões que você quer e solte). Nenhum vem ligado: na primeira abertura o app mostra a configuração, com uma sugestão para cada ação (Home, Select + Y e Start + Select). Um mesmo botão não pode servir para duas ações. (#116)
- Ajustes → TV: o modo console liga a Google TV / Android TV pela rede e troca para a entrada HDMI do PC; também pode colocá-la em espera ao voltar ao PC. (#126)
- Plano de fundo da interface Console: por padrão, uma colagem com as capas dos seus jogos instalados na Steam sob um gradiente escuro (o app só lê as imagens que a Steam já baixou). Dá para trocar por só o gradiente ou por uma imagem sua, em Sistema → Plano de fundo. (#117)
- Sons na interface Console ao mover o foco, escolher e voltar, criados pelo próprio app. Dá para desligar em Ajustes → Sons da interface. (#117)
- Interface Console: a aba Sistema dá acesso aos ajustes do modo PC (Playnite, TV, contador de FPS, Steam, tutorial e pasta de dados), com as opções de controle agrupadas, a escolha do layout dos botões (Automático, Xbox ou PlayStation) com prévia e um editor de atalhos com cartões e botões maiores. (#128, #131)

### Mudanças
- Telas e áudio agora são controlados pelas APIs do próprio Windows. O app não embute mais o MultiMonitorTool nem o SoundVolumeView, da NirSoft: o pacote fica só com código do projeto e o rtss-cli (MIT), o que abre caminho para assinar o executável e reduz alertas falsos de antivírus. As telas salvas, a saída de áudio escolhida e o backup da mesa continuam valendo. (#91, #97, #98, #99, #110, #119)
- Steam: ao voltar ao PC, o Big Picture é fechado e a janela da Steam vai para a bandeja, com o cliente ainda em execução. O pedido só vai para janelas da própria Steam, então jogos e outras janelas não são tocados, e nada acontece se houver um jogo rodando. Dá para desligar em Ajustes → "Mandar a Steam para a bandeja ao voltar ao PC". (#121, #131, #140)
- Publicar uma versão estável também abre o PR de atualização no winget (`winget install lippdev.ConsoleMode`). (#106)

### Correções
- Telas: ao voltar para o PC o layout volta idêntico ao de antes (a tela 2 não desliza mais para o lado) e a TV continua desligada. O resultado é conferido com o backup e refeito se preciso. (#134)
- Telas: um monitor girado (em retrato) volta em retrato ao restaurar a mesa; antes a rotação não era salva. (#108)
- Telas: a tela principal vem da flag do próprio Windows, então com telas clonadas não há mais ambiguidade. (#110)
- Playnite: quando ele demora para abrir, o app não volta mais para o PC depois de alguns segundos; só restaura a mesa quando o Playnite fecha de verdade. (#83)
- Áudio: se a troca da saída falhar, a sessão continua em vez de ser desfeita depois de as telas já terem sido trocadas. (#109)
- Controles: o DualSense (PS5) por Bluetooth e o DualShock são lidos direto por HID nos atalhos, na interface Console e no menu da sessão. (#130, #132)
- Controles: um controle que manda leituras impossíveis (muitos botões apertados ao mesmo tempo, direcional preso) é ignorado. (#115)
- Interface Console: navegar pelo controle não trava mais; "para cima" e "para baixo" funcionam entre colunas e, ao trocar de aba, o foco cai no primeiro item dela. (#117)
- Menu da sessão: o aviso que mostra o atalho no início da sessão não fica mais preso na tela. (#114)

### Atualizando da 1.5.1
- O app mostra o aviso: clique em **Atualizar agora**. As configurações, as telas salvas e a saída de áudio são mantidas.
- Os atalhos do controle precisam ser escolhidos de novo: quem usava o botão Home ou Start + Select confirma (ou troca) na configuração que o app mostra na primeira abertura.
- Os arquivos antigos do MultiMonitorTool e do SoundVolumeView ficam na pasta `tools` até você apagá-los à mão; o app não os usa mais.

## [1.6.0-beta.8]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Contador de FPS: o estilo salvo em Ajustes agora vale assim que a sessão começa. Antes, o contador só aparecia depois de alternar a linha "Contador de FPS" no menu da sessão. (#139)
- Voltar ao PC: o pedido de fechar o Big Picture só vai para janelas da própria Steam. Antes, um jogo em tela cheia (os feitos com SDL, como os da Valve e muitos indies) podia receber o pedido e fechar. (#140)

## [1.6.0-beta.7]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Novidades
- Contador de FPS sobre o jogo, pelo RivaTuner (RTSS), no estilo do Console Mode: escolha em Ajustes ou alterne com A na nova linha "Contador de FPS" do menu da sessão. Estilos: Afterburner (padrão; não mexe em nada), Desligado (nada na tela), Compacto (só o FPS), Detalhado (API, FPS e tempo de quadro) e Personalizado, em que você escolhe os itens, se ficam numa linha só e a cor dos números. Fora de "Afterburner", o OSD do MSI Afterburner fica escondido durante a sessão e volta sozinho ao voltar ao PC; a configuração do Afterburner não é alterada. (#138)

## [1.6.0-beta.6]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Menu da sessão: depois de instalar o ControlFS pela linha "Explorador de arquivos", o menu continua na frente e a linha diz "Instalado · aperte para abrir"; o ControlFS abre no próximo A. Antes ele abria sozinho atrás do jogo e o menu sumia. (#137)

## [1.6.0-beta.5]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Novidades
- Menu da sessão: sem o ControlFS instalado, apertar A em "Explorador de arquivos (ControlFS)" agora baixa e instala o ControlFS ali mesmo, sem sair do controle: a linha mostra o progresso, o instalador é conferido (SHA-256) antes de rodar e, ao terminar, o ControlFS abre em tela cheia. Se não der (sem internet, por exemplo), a linha avisa e o próximo A abre a página de download. (#136)

## [1.6.0-beta.4]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Menu da sessão: os cartões das janelas têm todos o mesmo tamanho e mostram o ícone certo de cada programa (também de apps da Microsoft Store), nítido na TV; a confirmação de fechar janela ganhou um cartão próprio com o ícone e o título da janela, "Cancelar" e "Fechar janela" em destaque. (#135)

## [1.6.0-beta.3]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Voltar do Big Picture agora fecha apenas a janela da Steam para a bandeja, mantendo o cliente em execução; jogos e outras janelas são preservados. (#131)
- Ajustes da interface Console: opções de controle agrupadas, escolha persistente do layout Automático/Xbox/PlayStation com prévia e editor de atalhos com cartões e botões maiores. (#131)

## [1.6.0-beta.2]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha/beta. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Menu da sessão: ← e → percorrem os cartões das janelas abertas pela posição, sem falhar; no último cartão da linha nada se move. (#133)
- Controles: o DualSense (PS5) por Bluetooth voltou a ser lido pelas teclas de atalho e pelo menu da sessão; o log registra o formato do primeiro relatório de cada controle Sony. (#132)

## [1.6.0-beta.1]
### Atenção: versão beta, não é a estável
- Esta é uma versão de teste da 1.6. A versão estável continua sendo a 1.5.1, e quem está nela não recebe esta atualização automaticamente: só quem ligou Ajustes → "Receber versões de teste (alpha e beta)" ou já está numa alpha. Se algo falhar, volte para a 1.5.1 e conte pelo botão de feedback (anexe o `consolemode.log`).

### Correções
- Telas: ao voltar para o PC o layout volta idêntico ao de antes (a tela 2 não desliza mais para o lado) e a TV continua desligada. Só voltam as telas que estavam ligadas, a TV é desconectada antes das posições, o resultado é conferido com o backup e refeito se preciso. (#134)

## [1.6.0-alpha.5]

### Correções
- Tela Console: leitura direta do DualShock por HID; overlay: navegação da lateral para as janelas, remoção do X dos cartões e logo do ControlFS. (#130)


## [1.6.0-alpha.4]
### Novidades
- Ajustes → TV: o modo console liga a Google TV / Android TV pela rede e troca para a entrada HDMI do PC; também pode colocá-la em espera ao restaurar. (#126)

### Correções
- Interface Console: a aba Sistema agora permite configurar atalhos personalizados e acessar os ajustes do modo PC, incluindo Playnite, Android TV, FPS personalizado, fechar a Steam, tutorial e pasta de dados. (#128)
- Menu da sessão: fechar uma janela pelo Alt+Tab interno agora pede confirmação; Cancelar mantém a janela aberta e devolve o foco ao cartão. (#127)

## [1.6.0-alpha.3]
### Novidades
- Menu da sessão: painel fixo no topo da lateral com o **Explorador de arquivos (ControlFS)**, o gerenciador de arquivos de código aberto da equipe, feito para o controle. Um toque abre o ControlFS por cima, sempre em tela cheia na tela da sessão (ou o traz para a frente se já estiver aberto); se não estiver instalado, abre a página de download. O Console Mode só o chama pelo `--start` dele, não o encerra nem envia F11 a outra janela se o Windows negar o foco. (#122)
- Menu da sessão (o atalho do controle, Select + Y na sugestão) redesenhado como o overlay do Steam (Shift+Tab): cobre a tela inteira, o jogo escurece e desfoca por trás, um painel lateral reúne as opções (volume com medidor, resolução, áudio, FPS, HDR) e no meio ficam sempre visíveis as **janelas abertas**, um ALT+TAB interno: o direcional escolhe, A traz a janela para a frente, X a fecha e B volta ao jogo (trocar de janela não encerra a sessão). O vidro fosco só aparece se os efeitos de transparência do Windows estiverem ligados (senão o painel fica escuro e sólido, e muda ao vivo se você trocar a configuração), e em alto contraste usa as cores do sistema. Tem foco que cresce, sons e animações (o painel entra deslizando, as linhas vêm em cascata e ao fechar ele some suavemente). Nesta alpha ele abre também **fora da sessão**, como prévia com um selo no topo, para testar sem ligar o modo console (nela o limite de FPS não aparece e "Voltar ao PC" vira "Fechar menu"). (#120)
- Interface Console redesenhada, com cara de console: barra no topo com três abas (Início, Sessão e Sistema) que você troca com LB/RB (L1/R1 no PlayStation) com uma animação de deslize, blocos das telas que mostram o que vai acontecer com cada monitor, ajustes rápidos com ícones e foco que cresce ao passar. Início traz o banner com Jogar agora e um resumo do setup atual (tela de jogo, áudio, iniciador e HDR/VRR), que abre cada escolha. (#117)
- Plano de fundo do modo Console: por padrão, uma colagem com as capas dos seus jogos instalados na Steam sob um gradiente escuro (o app só lê as imagens que a Steam já baixou; nada é embutido). Dá para trocar por só o gradiente ou por uma imagem sua, em Sistema → Plano de fundo. (#117)
- Sons na interface Console ao mover o foco, escolher e voltar (sons criados pelo próprio app, em volume baixo). Dá para desligar em Ajustes → Sons da interface. (#117)
- Atalhos do controle à sua escolha: o botão que abre o Console Mode, o do menu da sessão e o de voltar ao PC agora são configuráveis em Ajustes (basta segurar os botões que você quer e soltar no mesmo controle). A captura não mistura botões de controles diferentes. Nenhum vem ligado: na primeira abertura desta versão o app mostra a configuração, com uma sugestão para cada ação (Home, Select + Y e Start + Select). Um mesmo botão não pode servir para duas ações. Quem usava o botão Home ou Start + Select precisa escolher de novo. (#116)
- Ajustes → "Receber versões de teste (alpha e beta)": qualquer pessoa pode entrar nos testes das próximas versões pelo próprio app. Desligado por padrão; ao ligar, o app avisa que a versão pode ter bugs.

### Correções
- Menu da sessão: se o Windows não conseguir ativar a janela escolhida, o menu continua aberto para tentar de novo. (#120)
- Steam: ao voltar ao PC (botão, menu, atalho, link `stop` ou saindo do Big Picture) o Big Picture é sempre fechado e a Steam é chamada para fechar do jeito normal, o "Sair" dela, sem encerrar o processo à força. Antes ela ficava aberta e costumava ficar bugada. Não fecha a Steam se houver um jogo rodando, e dá para desligar em Ajustes → "Fechar a Steam ao voltar ao PC". (#121)
- Menu da sessão: o aviso que mostra o atalho no início da sessão não fica mais preso na tela; ele some sozinho depois de alguns segundos. (#114)
- Controles: um controle que manda leituras impossíveis pelo driver HID genérico (muitos botões apertados ao mesmo tempo, direcional preso) agora é ignorado também quando o Windows o expõe por Windows.Gaming.Input. O log avisa, e reabrir o app tenta de novo. (#115)
- Interface Console: navegar pelo controle não trava mais. "Para cima" (e "para baixo") funciona também quando o bloco de destino não está na mesma coluna, o foco não para mais em contêineres invisíveis e, ao trocar de aba, ele cai no primeiro item dela. (#117)
- Telas: um monitor girado (em retrato) mantém a rotação no backup do layout, então restaurar a mesa devolve o monitor em retrato. Antes a rotação nunca era salva nem restaurada. (#108)
- Playnite: quando ele demora para abrir, o app não volta mais para o PC depois de alguns segundos. Se o Playnite troca a janela de carregamento pela principal, o Console Mode passa a acompanhar a nova e só restaura a mesa quando o Playnite fecha de verdade. (#83)
- Áudio: se a troca da saída falhar, a sessão continua em vez de ser desfeita depois de as telas já terem sido trocadas. (#109)
- Telas: a tela principal vem da flag do próprio Windows, então com telas clonadas não há mais ambiguidade. (#110)

### Por trás dos panos
- Publicar uma versão estável agora também abre o PR de atualização no winget (`winget install lippdev.ConsoleMode`). Versões de teste ficam de fora. (#106)
- O código não cita mais o MultiMonitorTool nem o SoundVolumeView, e a limpeza dos arquivos antigos deles na pasta `tools` saiu: quem atualiza direto da 1.5 mantém esses dois arquivos até apagá-los à mão. (#119)
- O pacote embute só o rtss-cli; sobras de MultiMonitorTool/SoundVolumeView não entram mais no executável. (#110)

## [1.6.0-alpha.2]
### Mudanças
- A 1.6 é só código do projeto: saiu também a opção de voltar ao MultiMonitorTool / SoundVolumeView, e os arquivos antigos deles na pasta `tools` são apagados ao abrir o app. (#91)
- Telas e áudio são controlados pelas APIs do próprio Windows desde a 1.6.0-alpha.1; veja as notas dela abaixo. (#97, #98, #99)

### Atenção: versão alpha
- Ainda não validada em muitos setups de monitores e TV. Se algo falhar, volte para a 1.5.0 e conte pelo botão de feedback (anexe o `consolemode.log`). Quem usa a 1.5.0 estável não recebe esta versão automaticamente.

## [1.6.0-alpha.1]
### Novidades
- Telas e áudio agora são controlados pelas APIs do próprio Windows. O app não embute mais o MultiMonitorTool nem o SoundVolumeView, da NirSoft: o pacote fica só com código do projeto e o rtss-cli (MIT), o que abre caminho para assinar o executável e reduz alertas falsos de antivírus. (#91, #97, #98, #99)
- As telas salvas, a saída de áudio escolhida e o backup da mesa continuam valendo: os identificadores são os mesmos de antes.

### Atenção: versão alpha
- Esta versão ainda não foi validada em muitos setups de monitores e TV. Se algo falhar ao ligar a TV, desligar as outras telas ou restaurar a mesa, volte para a 1.5.0 e conte o que aconteceu pelo botão de feedback (anexe o `consolemode.log`).
- Quem usa a 1.5.0 estável não recebe esta versão automaticamente.

## [1.5.1]
### Novidades
- Ajustes → "Receber versões de teste (alpha e beta)": entre nos testes da 1.6 pelo próprio app. A 1.6 controla telas e áudio com código próprio, sem as ferramentas da NirSoft. Desligado por padrão; ao ligar, o app avisa que versões de teste podem ter bugs.

## [1.5.0]
### Novidades
- Interface Console: tela inicial e Ajustes em tela cheia, pensados para o controle (direcional/analógico, A/B) com controles Xbox e PlayStation. O modo Automático escolhe essa interface sempre que há um controle conectado. (#41, #42, #47)
- Menu da sessão sobre o jogo: segure Select + Y (Create + △ no PlayStation) para volume, resolução, saída de áudio, limite de FPS, HDR, "Voltar ao PC" e "Sair do Console Mode", em blocos na horizontal. Um aviso no canto lembra a combinação quando o jogo começa. (#46, #64)
- Atalhos do sofá: com o app na bandeja, segure o botão Home para entrar no modo console; durante a sessão, Start + Select volta para o PC. Funcionam também com DualSense e DualShock 4 via HID, sem Steam Input. (#61)
- Automação: links `consolemode://start`, `stop`, `show` e `menu`, `ConsoleMode.exe --stop` e uma API de controle local pelo named pipe `\.\pipe\ConsoleMode.Control`. Por @nextestudios. (#23, #24)
- Ajustes → "Testar controle" mostra ao vivo o que o Windows lê de cada controle e copia um diagnóstico; "Entrar ao conectar um controle"; pasta do Playnite manual para instalações portáteis; "Outros apps do desenvolvedor" (WakeOn, Next Boost). (#63)
- Botão de feedback que abre uma issue no GitHub já preenchida, notas da versão no idioma da interface e interface em espanhol. O instalador pergunta o idioma.

### Correções
- Atualização: o download não esgota mais o tempo em conexões lentas, e a interface Console consegue instalar a atualização, não só encontrar. (#49, #58)
- A navegação pelo controle nos Ajustes da interface Console não pula mais linhas nem desenha o anel de foco no lugar errado, e os botões do aviso de atualização têm anel de foco visível (preto). (#60, #73)
- Controles: um controle com falha não silencia mais os outros, e controles que o Windows lista com atraso (PlayStation, Bluetooth) passam a ser detectados.
- Os itens do menu da bandeja voltaram a funcionar, o app espera a tela de jogo ligar antes de desligar as outras e a janela normal do Steam não é mais confundida com o Big Picture.

### Atualizando da 1.4.0
- O app mostra o aviso: clique em **Atualizar agora**. As configurações são mantidas.
- Se a atualização a partir da 1.4.0 falhar com "HttpClient.Timeout of 15 seconds elapsing" (conexão lenta), baixe o instalador abaixo uma vez. Esse erro é do atualizador da 1.4.0 e está corrigido a partir da 1.5.0.

## [1.5.0-beta.11]
### Novidades
- Menu da sessão (Select + Y) com layout horizontal: blocos lado a lado e "Voltar ao PC" / "Sair do Console Mode" embaixo. No volume, A entra no ajuste (◀ ▶ muda, □/X deixa mudo, A ou B sai). (#64)
- Aviso no canto da tela do jogo alguns segundos depois de entrar: mostra qual combinação abre o menu (Select + Y, ou Create + △ no PlayStation). Não tira o foco do jogo. (#64)
- Ajustes → "Outros apps do desenvolvedor": WakeOn (automação com Wake-on-LAN) e Next Boost (otimização do Windows). (#63)

### Correções
- Menu da sessão: com controle de PlayStation, o menu abria mas o controle não respondia dentro dele. Agora o menu lê o controle direto por HID, mesmo com o jogo em primeiro plano. (#64)

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 ou uma beta anterior recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas. Quem está na beta.8 e vê o erro de tempo esgotado ao atualizar: baixe o instalador abaixo uma vez.

## [1.5.0-beta.10]
### Correções
- Select + Y (menu sobre o jogo) e Start + Back (voltar pra mesa) agora funcionam com controles de PlayStation (DualSense e DualShock 4, USB ou Bluetooth) sem Steam Input: o app lê o controle direto por HID. No controle da Sony: Create/Share + Triângulo abre o menu; Options + Share volta pra mesa; o botão PS vale como Home. (#61)
- Esses atalhos também paravam de funcionar quando "Abrir com o botão Home do controle" estava desligado. (#61)
- Ajustes na interface Console: navegando com o controle, "Como desligar as outras telas" era pulada e o anel de foco aparecia no lugar errado. (#60)

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 ou uma beta anterior recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas. Quem está na beta.8 e vê o erro de tempo esgotado ao atualizar: baixe o instalador abaixo uma vez.

## [1.5.0-beta.9]
### Correções
- Atualização: o download não falha mais com "HttpClient.Timeout of 15 seconds elapsing" em conexões lentas. Agora só é cancelado se ficar 30 s sem receber dados. Quem está na beta.8 e recebe esse erro: baixe o instalador abaixo uma vez; as próximas atualizações pelo app funcionam. (#58)
- Tela inicial Desktop: "Controle detectado" virou um aviso temporário (toast) que aparece por alguns segundos quando um controle conecta, em vez de ficar fixo no cabeçalho. (#58)

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 ou uma beta anterior recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas.

## [1.5.0-beta.8]
### Correções
- Tela inicial Desktop: o aviso "aperte A para o modo console" fica limitado em largura, com reticências, e mostra o texto completo ao passar o mouse; traduções longas não esticam mais o cabeçalho. (#56)

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 ou uma beta anterior recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas.

## [1.5.0-beta.7]
### Novidades
- Ajustes → "Testar controle": mostra ao vivo o que o Windows entrega de cada controle (origem, botões por índice, D-pad, analógicos) e copia um diagnóstico para a issue. O log de abertura lista os controles. Para quem o controle aparece mas não responde (DualSense com Steam aberto, por exemplo).
- API de controle local: com o app aberto, o named pipe `\\.\pipe\ConsoleMode.Control` recebe uma linha JSON (`status`, `start`, `stop`, `show`) e responde com o estado (ativo, restaurando, modo, versão). Só o usuário logado e o LocalSystem conectam. Por @nextestudios. (#24)
- `ConsoleMode.exe --stop` restaura a mesa pela linha de comando, como o `consolemode://stop`. Por @nextestudios. (#23)

### Correções
- Controle: um dispositivo que falha na leitura não silencia mais os outros; controles que o Windows expõe como Gamepad sem XInput responder passam a ser lidos (antes eram pulados); DualSense/DualShock via HID caem no mesmo caminho quando o XInput está vazio.
- Interface Console: o aviso de atualização agora tem um jeito de instalar, não só de encontrar. Antes o botão "Atualizar agora" só existia na tela Desktop; na Console, "Procurar agora" achava a versão nova e não dava pra fazer nada com ela. (#49)

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 ou uma beta anterior recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas.

## [1.5.0-beta.6]
### Novidades
- Interface Desktop navegável pelo controle: D-pad/analógico movem, A ativa (listas, interruptores, cards), B fecha a lista ou volta de Ajustes, Start abre/fecha Ajustes, Y vai para a interface Console; no tutorial, A avança e B pula. Baseado no PR #17 de @nextestudios.

### Correções
- O controle deixava de responder de vez se um controle desconectasse no meio de uma leitura; agora a leitura só pula a amostra. Também vindo do PR #17. (#47)
- Navegação por controle: o primeiro toque só mostra o anel de foco; em listas roladas o foco cai na ordem de tabulação quando a busca espacial não acha nada; diagonais no D-pad contam como vertical; a leitura só vale com a janela em primeiro plano (verificação por janela, não por evento).
- Menu da sessão: com o jogo aberto, segure Select + Y para abrir um menu sobre o jogo com volume, resolução, saída de áudio, limite de FPS, HDR, "Voltar ao PC" e "Sair do Console Mode". Também por `consolemode://menu`.

### Versão beta
- Pré-release: quem usa uma 1.5.0-beta recebe o aviso dentro do aplicativo. Quem está na 1.4.0 não recebe; para testar, baixe os arquivos abaixo.

## [1.5.0-beta.5]
### Novidades
- Interface Console: os ajustes de lista (abrir em, áudio, resolução, FPS, como desligar, idioma, interface) abrem um seletor com todas as opções, com foco na atual; A escolhe, B volta. Antes era preciso ir apertando A para ciclar.
- Na interface Desktop, com um controle detectado, aparece "aperte A para o modo console"; A ou Start trocam a interface.
- Interface em espanhol. Sem escolha salva, o app segue o idioma do Windows (português, espanhol ou inglês). Adicionar um idioma agora é só incluir um `Strings.<código>.json`.

### Correções
- O modo Automático não via controles que o Windows lista com atraso (PlayStation, Bluetooth) e abria em Desktop. Agora o app detecta de novo quando um controle aparece e também 1,5 s e 4 s após abrir.
- Na interface Console, o controle às vezes não respondia até trocar de tela: o listener não ligava na primeira vez.

### Versão beta
- Pré-release: quem usa uma 1.5.0-beta recebe o aviso dentro do aplicativo. Quem está na 1.4.0 não recebe; para testar, baixe os arquivos abaixo.

## [1.5.0-beta.4]
### Novidades
- Opção "Entrar ao conectar um controle" (desligada por padrão): com o app na bandeja, ligar ou conectar um controle entra no modo console. Ignora os primeiros 15 s após abrir e 30 s após restaurar.

### Versão beta
- Pré-release: quem usa uma 1.5.0-beta recebe o aviso dentro do aplicativo. Quem está na 1.4.0 não recebe; para testar, baixe os arquivos abaixo.

## [1.5.0-beta.3]
### Novidades
- Ajustes → "Pasta do Playnite": escolha o Playnite.FullscreenApp.exe manualmente para instalações portáteis, que a detecção automática não encontra.

### Correções
- O idioma escolhido no instalador agora vale para o aplicativo. Sem escolha salva, o app segue o idioma do Windows (português → pt-BR; qualquer outro → inglês) em vez de abrir sempre em português.

### Versão beta
- Pré-release: quem usa a 1.5.0-beta.1 ou beta.2 recebe o aviso dentro do aplicativo. Quem está na 1.4.0 não recebe; para testar, baixe os arquivos abaixo.

## [1.5.0-beta.2]
### Novidades
- Segurar o botão Xbox do controle por 1 segundo, com o app na bandeja, entra no modo console sem tocar no PC. Durante a sessão, segurar Start + Select por 1 segundo volta ao PC. Só controles Xbox (XInput); pode ser desligado em Ajustes.
- Opção "Toque curto no botão Xbox": o app desliga o atalho do controle para a Game Bar e avisa se a Steam também estiver usando o botão.
- Interface Console: cartões grandes em tela cheia, navegados pelo controle (D-pad ou analógico, A, B, Start, Y) ou pelo teclado, com ajustes rápidos que trocam de valor ao apertar A. Em Ajustes → Interface escolha Automático (Console quando há controle), Desktop ou Console; um botão na tela troca na hora.
- Links `consolemode://start`, `consolemode://stop` e `consolemode://show` para automação (Stream Deck, launchers, scripts).

### Versão beta
- Pré-release: quem usa a 1.5.0-beta.1 recebe o aviso dentro do aplicativo. Quem está na 1.4.0 não recebe; para testar, baixe os arquivos abaixo.

## [1.5.0-beta.1]
### Novidades
- Botão de feedback na tela inicial: abre uma issue no GitHub já preenchida com a versão do aplicativo e do Windows, para enviar sugestões e relatar bugs.
- O aviso de nova versão mostra as novidades no idioma da interface.
- O instalador pergunta o idioma, já sugerindo o do Windows. As atualizações feitas pelo aplicativo mantêm a escolha anterior.

### Correções
- Os itens do menu do ícone na bandeja voltaram a funcionar.
- O aplicativo espera a tela do jogo ligar antes de desligar as demais.
- A janela comum da Steam não é mais confundida com o Big Picture.
- As informações do resumo na tela inicial quebram linha em vez de ficarem cortadas.
- O atalho de um clique agora se chama "Console Mode 1 Click".

### Versão beta
- Esta beta é a versão principal para download. Quem usa a 1.4.0 recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. As configurações são mantidas.
- Depois de atualizar, o aplicativo também avisa sobre as próximas betas, além da 1.5.0 final.

## [1.4.0]
### Novidades
- Interface em inglês (Estados Unidos), além do português do Brasil. O idioma é escolhido em Ajustes e muda na hora, sem reiniciar o aplicativo.

### Correções
- Os nomes das resoluções ("Não alterar", "(cache)", "(estimado)") e os botões Ativado/Desativado agora acompanham o idioma escolhido.
- Resoluções guardadas em cache não perdem mais a indicação "(cache)" quando aparecem junto das resoluções estimadas.
- O aviso de nova versão mostra o primeiro item das novidades, e não mais o título "Novidades".

### Como atualizar
- Quem usa a 1.3.0 recebe o aviso dentro do aplicativo: basta clicar em **Atualizar agora**. A versão instalada se atualiza sozinha e a portátil troca o próprio arquivo e reabre.
- As configurações são mantidas. O idioma continua em português até você escolher **English** em Ajustes.

## [1.3.0]
### Novidades
- Interface nativa para escolher em qual tela jogar e o que fazer com as demais.
- Organização das telas conforme a posição real delas na Área de Trabalho.
- Navegação com controle, tutorial inicial e confirmação para ajudar a evitar uma tela sem imagem.
- Ajustes para resolução, taxa de atualização, áudio, HDR, VRR e limite de quadros por segundo.
- Instalador por usuário, sem exigir permissões de administrador, além da versão portátil.
- Aviso de novas versões pelo GitHub, com atualização para as versões instaladas e portáteis.
