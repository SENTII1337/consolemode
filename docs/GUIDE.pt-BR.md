# Guia do Console Mode

Detalhes que não cabem no [README](../README.pt-BR.md).

[English](GUIDE.md) · Português (Brasil) · [Español](GUIDE.es-ES.md) · [Deutsch](GUIDE.de-DE.md) · [Français](GUIDE.fr-FR.md) · [Русский](GUIDE.ru-RU.md) · [Polski](GUIDE.pl-PL.md)

## Início e atalhos do controle

No **Início**, use **Jogar agora** para iniciar com as verificações de tela. **…** abre os ajustes da sessão. O teste de conexão da TV fica em **Sistema → TV** e só roda quando você o solicita. Selecione um cartão de atalho para editar a combinação exibida.

Em perfis novos, o atalho do painel só funciona na sessão. Após uma atualização, se o menu estiver sem atalho, o aplicativo oferece a combinação uma vez. Suas escolhas são mantidas. Defina ou remova atalhos em **Sistema → Controle**. O aplicativo avisa sobre conflitos. **Select + X / Create + □** abre a Visão de Tarefas por padrão.

Após a atualização, desative **Menu da sessão fora do modo console** para usar o atalho só na sessão. Se PS ou Xbox Guide estiver atribuído a Home, escolha **Ação do botão Home → Iniciar sessão do console** para iniciar a sessão pela área de trabalho e deixar o botão livre para o Steam durante o jogo.

Se o Windows não detectou telas enquanto o PC estava bloqueado, traga o Console Mode para a frente ou tente iniciar a sessão de novo pela bandeja ou pelo controle. O aplicativo consulta a lista vazia novamente e mantém a TV escolhida. Você ainda pode atualizar a lista completa nas configurações.

### Ajustes do controle, das telas e da TV

- Os ajustes rápidos verificam se há modos de vídeo e saídas de áudio disponíveis. Abra a opção para ver a lista atual. Se desconectar a TV ou o fone de ouvido, confira o dispositivo antes de confirmar.
- O menu verifica o RTSS em segundo plano durante a sessão. O contador de FPS funciona sem o `rtss-cli`. Para limitar os FPS, é preciso ter uma cópia verificada dessa ferramenta.
- Para usar o toque curto, atribua apenas o botão **PS / Xbox Guide** ao atalho Home. As outras combinações exigem que você segure os botões. Mesmo se mudar o atalho, você pode desligar o toque curto para restaurar o botão da Game Bar.
- Se remover a função **Jogar aqui**, escolha uma tela de jogo antes de iniciar. Atualizar a lista mantém a função das outras telas. Se a unidade do Playnite portátil estiver desconectada, reconecte-a e atualize os ajustes ou escolha outro inicializador.
- No menu do Console Mode em tela cheia você pode editar os atalhos e mudar o idioma. Volte à área de trabalho antes de mudar a função das telas ou testar a TV.
- Samsung e Android TV guardam endereços de Wake-on-LAN separados. Se você já usa Android TV, deixe o controle da Samsung desmarcado no assistente para manter essa configuração.

## Da biblioteca ao jogo em execução

Em **Sistema → App → Página inicial**, escolha **Início**, **Biblioteca** ou **Só favoritos**. A configuração inicial e a recuperação têm prioridade. A abertura direta do iniciador, o início na bandeja e os atalhos continuam funcionando como antes.

Para acessar os jogos a partir da bandeja, defina **Ação do botão Home** como **Abrir menu do Console Mode** e use o atalho Home. O atalho **Menu da sessão** abre a sobreposição. Nela, os botões de ombro alternam entre os ajustes rápidos e o menu completo.

1. Abra **Biblioteca** com um botão de ombro. O app lê os manifestos locais do Steam, mostra seis jogos por página e mantém até 12 capas na memória. Atualize a lista depois de mover ou remover um jogo. Mesmo sem capa, você pode jogar.
2. Use **Adicionar jogo (.exe, .url)** para incluir um programa confiável ou um atalho do Steam ou [Playnite](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html). O app lê o identificador do jogo, ignora o ícone e recusa comandos extras. Após enviar o pedido ao Playnite, o estado do jogo fica desconhecido.
3. Use **X / □** ou **Ctrl+F** para pesquisar com o teclado na tela. Em **Sistema**, escolher um resultado leva o foco ao ajuste. Marque favoritos com a estrela ou **☰ / Options**. Ordene por nome, atividade recente ou favoritos.
4. Escolha um jogo com **A / ✕**. Na primeira vez pode ser preciso confirmar a imagem. No Steam, aguarde a confirmação de que o jogo está em execução. Se ela não chegar, o jogo ainda pode estar abrindo. Se o iniciador travar, volte pelo menu da sessão ou pela bandeja.

### Perfil e histórico local

Na engrenagem de um jogo do Steam ou programa local, escolha **Usar o padrão da sessão** para cada campo que deve seguir a sessão. **Redefinir** limpa o formulário. Salve para valer nos próximos inícios. Conforme o jogo e o equipamento, ajuste resolução, frequência, HDR, saída de áudio e limite do RTSS. Se o iniciador abrir outro processo, talvez só os argumentos estejam disponíveis. Os argumentos só valem ao abrir pela biblioteca e substituem os habituais do programa. Ficam em texto simples, portanto evite senhas e códigos de acesso. [O jogo do Steam precisa aceitar argumentos](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

Em **Biblioteca → Histórico de partidas**, ative a gravação e salve. Ela vem desligada. O app guarda até 100 sessões concluídas neste PC, conta apenas intervalos confirmados e mostra médias de CPU e GPU do sistema quando a sobreposição do RTSS fornece amostras. Desligar a gravação mantém as entradas antigas. Apague uma ou todas sem afetar o histórico do Steam.

### Ajustes rápidos e recuperação

- **LB / RB**, **L1 / R1** ou **F2** alternam entre ajustes rápidos e o menu completo da sessão. Use o menu completo para ver janelas e a engrenagem do cartão da biblioteca para editar o perfil do jogo.
- No teste do controle, aperte um botão para identificar o controle ativo e confira conflitos de atalhos. Nem todo controle informa a bateria ou o tipo de conexão. Depois de reconectar, solte os botões antes de usar um atalho.
- Em **Sistema → Extras opcionais**, **Plano de energia da sessão** seleciona temporariamente um plano existente do Windows. É experimental e vem desligado. A restauração respeita ajustes manuais posteriores do plano e do limite do RTSS.
- Cancele a preparação com **B / ○** ou **Esc**. Para voltar em uma emergência, use **Ctrl+Alt+Shift+R**. Se o atalho estiver ocupado, escolha **Restaurar setup** na bandeja. Reconecte telas ausentes e tente de novo. Em **Sistema → Atalho, ajuda e dados**, escolha **Salvar diagnóstico em arquivo de texto**. O relatório local inclui até 50 linhas do registro e oculta credenciais conhecidas e nomes de perfis do Windows nos caminhos. Revise antes de compartilhar.

## Abrir o menu primeiro e depois jogar na TV

1. Se quiser abrir o Início em tela cheia, defina um atalho separado em **Sistema → Controle** e escolha **Abrir menu do Console Mode** como ação do botão Home.
2. Por padrão, PS / Xbox Guide fica livre para o Steam durante a partida. Se você atribuir esse botão, **Guide button focuses Steam** também pode abrir o Steam. Troque a combinação se os dois responderem.
3. Na Home, escolha **Menu do Console Mode** como iniciador e use **Jogar agora**. O app prepara a TV e move seu próprio menu para ela em tela cheia, sem abrir um iniciador externo ainda.
4. Escolha Steam Big Picture, Playnite, Xbox ou um app personalizado e use **Abrir iniciador selecionado**. Fechar Big Picture, Playnite ou o app acompanhado volta ao menu do Console Mode na TV, mantendo a sessão ativa.

**Voltar ao PC** restaura a mesa e devolve a janela do Console Mode ao estado anterior no desktop. Escolher Steam, Playnite ou outro iniciador diretamente antes de **Jogar agora** mantém o início direto original; abrir primeiro o menu é opcional.

Com a ação Home configurada para mostrar o menu e o atalho definido, fechar a janela principal pelo **X** mantém o Console Mode na bandeja; PS / Xbox pode abri-la novamente. **Sair** no menu da bandeja fecha o app por completo.

## RDR2 na TV e volta ao jogo

Depois de confirmar a tela no Windows, o Console Mode ajusta automaticamente a resolução e a frequência no `system.xml` válido e existente do RDR2 antes de abrir o inicializador. Isso também vale para jogos iniciados depois pelo Big Picture. A qualidade gráfica, a API de renderização e o modo de janela são preservados. Se o arquivo faltar, estiver ilegível ou o jogo já estiver rodando, a sessão continua sem o ajuste.

Segure **Create + △** ou **View/Select + Y** por **1 segundo** para abrir o painel compacto. Solte e repita para fechá-lo. **○ / B / Esc** volta um nível e, na raiz, devolve o foco à janela anterior do jogo se ainda existir. A sessão continua ativa.

Uma cópia guarda os valores originais antes da gravação. Na volta ou na recuperação, só são restaurados os campos que ainda têm os valores aplicados. Se o jogo estiver aberto, a restauração aguarda o fechamento, mesmo após reiniciar o aplicativo. O perfil do jogo pode mudar o modo depois.

O jogo ou o Steam também pode receber os botões. O painel não abre se o aplicativo detectar a sobreposição do Steam em primeiro plano. Não há garantia de entrada exclusiva, pausa ou visibilidade em tela cheia exclusiva. Experimente o modo sem bordas ou outro atalho.

O [Toggle-UAC.bat](../build/Toggle-UAC.bat), separado e em inglês, continua sendo uma ferramenta manual com **Disable UAC**, **Enable UAC** e **Exit**. Exige permissão de administrador e altera `EnableLUA` em todo o Windows; desligá-lo reduz a proteção e exige reinicialização manual do Windows. As opções do instalador usam seu próprio auxiliar somente após seleção explícita.

## Notificações do Windows e ajustes opcionais do instalador

**Silenciar notificações ao jogar** vem ligado nos ajustes de Sistema. Nas versões compatíveis do Windows, o modo silencioso só começa depois que a tela de jogo estiver pronta e a confirmação dela tiver sucesso. Voltar ao PC restaura o estado anterior; a recuperação também trata sessões interrompidas. Um perfil de notificações diferente escolhido manualmente durante a sessão é preservado. Alarmes do Windows ainda podem aparecer.

O instalador oferece duas opções separadas e desmarcadas: ocultar perguntas de acesso do firewall em redes privadas/públicas e desativar o UAC em todo o Windows. Somente escolhas explícitas pedem uma autorização de administrador para o conjunto. As opções não ficam memorizadas para reinstalação e atualizações silenciosas sempre as ignoram. Ocultar perguntas mantém o firewall e suas regras, sem conceder acesso à rede. Desativar o UAC reduz a proteção e exige reinicialização manual. O instalador nunca força uma reinicialização; desinstalar o Console Mode mantém esses ajustes do Windows como escolhidos.

## Modos e restauração

A tabela abaixo descreve os inícios diretos dos iniciadores. Com **Menu do Console Mode**, fechar um iniciador volta ao menu nativo na TV; use **Voltar ao PC** para restaurar a mesa.

| Modo | Ao sair |
|------|---------|
| **Steam Big Picture** | Restauração automática (app na bandeja) |
| **Playnite tela cheia** | Restauração automática (app na bandeja) |
| **Modo Xbox** | Manual — *Restaurar agora*, menu da bandeja ou reabrir a janela |
| **Aplicativo personalizado** | Restauração automática quando o app (ou o processo escolhido para acompanhar) fecha |

Após uma interrupção, o Console Mode tenta restaurar as telas, o áudio, os ajustes do RTSS, os ícones e o ponteiro na próxima abertura, inclusive ao entrar no Windows. Se não confirmar as telas da mesa, ele não coloca a TV em espera nem troca a entrada. O backup continua disponível depois de duas tentativas automáticas. Reconecte os dispositivos e escolha **Restaurar setup** na bandeja para tentar de novo.

Se a mudança de equipamento for definitiva, inicie uma sessão pela janela principal e escolha **Usar a mesa atual**. O app arquiva os arquivos anteriores numa subpasta `recovery-…` da pasta de dados e pede a confirmação da nova tela de jogo. O início automático não faz essa escolha.

**Aplicativo personalizado** abre qualquer `.exe` que você escolher (RetroArch, outro launcher…) a partir da própria pasta, com argumentos opcionais, e move a janela dele para a tela de jogo. A sessão termina alguns segundos depois que esse processo fecha. Dá para adicionar quantos quiser: cada um vira um bloco no Início com o ícone do programa (**+ Adicionar app** no fim da fileira), e em Sistema dá para trocar ou remover o selecionado. Se o exe só abre outro programa e fecha (um launcher intermediário), o Console Mode passa a acompanhar esse programa sozinho; **Processo a acompanhar** só é preciso quando ele errar (digite ali o nome do processo do programa de verdade). Se o processo acompanhado nunca aparecer, a sessão continua até você encerrá-la (segurar Start + Select, o menu da sessão ou a bandeja).

Se houver vários processos possíveis, digite o nome do executável do jogo em **Processo a acompanhar**. O Console Mode só move uma janela identificada e limita as buscas automáticas pelo programa aberto pelo launcher. É sempre possível voltar pelo menu da sessão ou pela bandeja.

**Navegador (JoyChromium)** fica fixo no menu da sessão, logo abaixo do explorador de arquivos ControlFS: o [JoyChromium](https://github.com/lippdev/joychromium), o navegador para a TV que se usa com o controle, abre em tela cheia por cima do jogo, na tela da sessão. Se ele não estiver instalado, o primeiro clique baixa a versão mais recente (conferida pelo SHA-256 do GitHub) e instala, e o próximo abre. Voltar ao PC com ele ainda aberto o tira da tela cheia e o deixa como janela, com as abas.

Também dá para restaurar a qualquer momento pela bandeja (*Restaurar setup* / *Mostrar janela*). Com cortinas pretas, **ESC** remove o overlay.

Ao usar as cortinas pretas, o aplicativo confere a posição das telas depois de ajustar a resolução e o HDR. Se uma janela preta puder cobrir a tela de jogo ou o Windows não conseguir criá-la, o Console Mode cancela o início e tenta restaurar a área de trabalho.

No menu completo, **Voltar ao PC** restaura a área de trabalho. **Sair do Console Mode** também fecha o aplicativo. **Y / △** ou **F1** abre o guia.

Se a TV for desconectada **durante a sessão**, abra o menu na tela disponível e escolha **Voltar ao PC**. Para alterar a resolução ou o HDR, reconecte a tela de jogo e reabra o menu.

Fora da sessão, ative o atalho do menu em **Sistema → Controle** ou use a bandeja ou `consolemode://menu`. A prévia usa a tela de jogo ativa ou a principal. Mudanças de tela e áudio permanecem. Os ajustes de FPS exigem uma sessão.

Ao voltar ao menu integrado do Console Mode, o aplicativo verifica a posição atual da tela de jogo. Se a TV estiver indisponível, o menu da sessão abre na tela principal para você voltar ao PC. Reconecte a TV e reabra o menu para ajustar a resolução e o HDR.

O **atalho da visão de tarefas** faz pelo controle o que o Win + Tab faz: abre a visão de tarefas do Windows com todas as janelas abertas, numa sessão ou fora dela. Com ela aberta, o direcional ou o analógico esquerdo escolhe a janela (segurar repete), **A** abre e **B** fecha; o atalho de novo também fecha. Ele já vem ligado com **Select + X**; troque ou desligue em **Sistema → Controle → Atalho do controle para a visão de tarefas** (o botão Xbox sozinho também serve, segurado, se não estiver no atalho de abrir o Console Mode). Nas três primeiras vezes, um aviso mostra os botões antes de a visão abrir, porque nada aparece por cima dela. Com controle Xbox, quem move a seleção é o próprio Windows; com controle PlayStation, que o Windows não entende ali, é o Console Mode (desligue em **Navegar na visão de tarefas com controle PlayStation** se usar DS4Windows ou o Steam Input e os comandos se repetirem).

## A interface

O Console Mode tem uma interface só, feita como a de um console: ocupa a tela toda e funciona com controle Xbox ou PlayStation, mouse ou teclado (clique numa aba ou use Page Up / Page Down; Enter e Esc fazem o papel de A e B). Na primeira vez que você abre, um tour guiado passa pelas abas, pelos iniciadores, pelo botão de jogar, pelas telas, pelos ajustes rápidos e pelos atalhos do controle; cada parada avança sozinha depois do tempo de ler (a barra embaixo do cartão mostra quanto falta), **A** avança na hora e **B** pula. Para ver de novo: **Sistema → App → Tutorial**. Enquanto carrega, o app mostra uma abertura com o logo e um som de entrada; qualquer botão pula, de vez em quando, de surpresa, vem uma inspirada no Xbox 360 ou no PS4, com o som do console; **Sistema → App** escolhe um estilo (o que acaba com as surpresas), mostra a abertura na hora e desliga a abertura ou só o som.

O **Início** mostra os seus iniciadores numa fileira no topo (Steam Big Picture, Playnite, modo Xbox): **A** num deles escolhe o que abre, e **Jogar agora** logo abaixo começa. O bloco **+** no fim adiciona um aplicativo seu; num deles, **☰** (OPTIONS no PlayStation) ou o botão direito do mouse abre o menu dele, com **Remover da Início**. A linha embaixo do nome diz onde você vai jogar e o que muda (áudio, resolução, FPS, HDR, VRR); o botão redondo ao lado de Jogar agora abre a **Sessão**, com as telas e os ajustes rápidos.

A aba **Sistema** lista as categorias à esquerda (Tela de jogo, Ao entrar no modo console, Controle, TV, Extras opcionais, App, Atalho, ajuda e dados, Outros apps do desenvolvedor). Passar por uma categoria mostra as opções dela à direita; **A** ou a direita entra nelas, e **B** ou a esquerda volta para as categorias.

Em **Sistema → Controle**, escolha o layout dos botões: **Automático**, **Xbox** ou **PlayStation**. A prévia e os nomes dos atalhos acompanham a escolha, que fica salva ao fechar o app. Isso muda os símbolos exibidos; as entradas do controle mantêm o mapeamento existente.

A aba **Sistema** reúne todos os ajustes, incluindo os atalhos do controle, Playnite, controle da TV, FPS personalizado, o layout do contador de FPS, os argumentos do aplicativo personalizado, o relatório de diagnóstico e a pasta de dados. Os valores permanecem salvos ao reabrir o app.

Abra a ação de atalho que deseja configurar, escolha **Definir** ou **Alterar**, segure a combinação desejada em um único controle e solte os botões. **Remover** desativa aquele atalho. Durante a captura, os botões não navegam pela interface; use **Cancelar** ou **Esc** para interrompê-la. Fora da captura, **B** volta do editor. Campos de endereço e FPS personalizado aceitam digitação por teclado.

Ao voltar do Big Picture, **Mandar a Steam para a bandeja ao voltar ao PC** fecha a janela do cliente e mantém a Steam em execução. Com a opção desligada, o cliente desktop fica aberto. As janelas da Steam são preservadas quando há jogo rodando ou não é possível verificar esse estado.

Trocar a tela principal pode fazer o Windows embaralhar os ícones da área de trabalho. **Devolver os ícones da área de trabalho ao lugar** (ligado por padrão) salva a posição deles antes da sessão e os coloca de volta depois que a mesa é restaurada. Não faz nada quando **Organizar ícones automaticamente** está ligado na área de trabalho, porque aí o próprio Windows os arruma. **Esconder os ícones da área de trabalho na sessão** (desligado por padrão) some com eles enquanto a sessão roda, para o visual limpo de console, e os mostra de novo ao voltar ao PC; ícones que já estavam escondidos continuam assim, e uma sessão interrompida os mostra de novo na próxima abertura.

**Tirar o ponteiro do mouse do caminho** (ligado por padrão): quando o iniciador aparece na TV, o ponteiro vai para o canto inferior direito da tela de jogo, e de novo alguns segundos depois, porque a Steam o recentraliza ao abrir o Big Picture. Ao voltar ao PC, ele volta para onde estava. Esconder o ponteiro de vez continua sendo uma escolha no menu da sessão.

**Acordar o PC pelo controle** consulta os dispositivos oferecidos pelo Windows ao abrir os ajustes do controle. Escolha um dispositivo e autorize no Windows. O aplicativo lê o estado novamente. Teste após suspender o PC e confira `powercfg /lastwake`. Uma resposta vazia é inconclusiva. Essa função é independente do Wake-on-LAN da TV, da hibernação e da inicialização do PC desligado.

**Perfis por jogo** dão a cada jogo da Steam sua própria resolução, HDR, limite de FPS e saída de áudio. Com o jogo rodando, abra o menu da sessão e escolha **Perfil do jogo → Salvar os ajustes atuais para…**: o que a tela de jogo usa naquele momento fica salvo. Da próxima vez que esse jogo abrir durante uma sessão, o Console Mode aplica o perfil e, quando o jogo fecha, a tela volta a ser como era. O jogo é detectado pela Steam, seja ele aberto pelo Big Picture, pelo Playnite ou pelo app Xbox. Os perfis salvos ficam em Sistema → Ao entrar no modo console → **Perfis por jogo**, onde dá para apagá-los.

Para um jogo fora da Steam, adicione o `.exe` ou launcher como **Aplicativo personalizado**. Por exemplo, adicione o Epic Games Launcher e informe em **Processo a acompanhar** o nome do executável do jogo, como `Jogo.exe`. Abra esse bloco, inicie o jogo e salve o perfil pelo menu da sessão. O processo precisa ser identificado sem ambiguidade e estar acessível no Windows. O perfil acompanha o caminho completo do executável. Jogos que usam o mesmo executável compartilham um perfil. Se mudar o jogo de pasta, salve o perfil de novo. Um jogo detectado pela Steam tem prioridade. Fechar o jogo acompanhado volta ao menu nativo ou ao PC mesmo com o launcher aberto.

O perfil só restaura as opções que cobre e cujo valor original estava disponível. Por exemplo, um perfil apenas de FPS preserva a troca manual da saída de áudio ao fechar o jogo. Se o jogo foi o primeiro a definir um limite no RTSS na sessão, ao sair voltam os ajustes globais anteriores do limitador.

## API de controle local

Depois da configuração inicial, `consolemode://menu` abre a prévia na área de trabalho mesmo com o app fechado. A configuração inicial ou um aviso de recuperação tem prioridade. O menu da sessão também fica na bandeja. Se os pedidos de iniciar e parar chegarem durante o carregamento, o de parar prevalece.

Os links `consolemode://` não dão resposta. Ferramentas que precisam de uma — um agente de controle remoto rodando como serviço do Windows, um plugin de Stream Deck que mostra se o modo console está ligado — podem usar o named pipe `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` com o app aberto: envie uma linha JSON e receba outra.

```
→ {"cmd":"status"}          // ou "start", "stop", "show"
← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
```

Envie uma linha UTF-8 de até 4096 bytes com um único campo `cmd` em até cinco segundos. O canal aceita até oito clientes locais simultâneos, apenas do usuário conectado ou do LocalSystem. `status` apenas consulta o estado. `start`, `stop` e `show` usam as ações normais do app. Em caso de falha, a resposta traz `ok:false` e `error`. Se aparecer `restorePending:true`, confira o app antes de iniciar outra sessão.

## Configuração inicial e polonês

Na primeira abertura interativa, um assistente de três etapas ajuda a escolher a TV, a tela de jogo e seu modo de vídeo e, por fim, o iniciador e um teste da TV. O layout das telas do Windows só muda ao iniciar uma sessão. Para reabrir, use **Sistema → App → Configuração inicial**.

**Polski** está disponível em todo o app e no instalador. O Windows em polonês ou a escolha desse idioma no instalador o seleciona automaticamente; também é possível escolher em **Sistema → App → Idioma**. O seletor oferece os sete idiomas compatíveis.

## Controle da TV

Sistema → **TV** pode acordar uma TV compatível e selecionar a entrada HDMI do PC. **Não controlar** não envia nada. Antes de acordar a TV no início da sessão, o Console Mode salva a disposição das telas e as saídas de áudio padrão para poder desfazer as mudanças feitas pelo Windows ao conectar o HDMI. Uma falha na preparação da Samsung cancela o início e aciona a restauração. Por padrão, a Samsung continua ligada. Falhas no controle da Android TV não bloqueiam o início. A Android TV também pode executar um comando e entrar em espera após a restauração da mesa.

A maioria das placas de vídeo de PC não envia HDMI-CEC, então essas integrações usam a rede local. A imagem e o áudio continuam passando pelo cabo HDMI do PC.

### Samsung Tizen (rede)

A integração atende TVs Samsung Tizen que oferecem a interface IP Remote local. Busca, pareamento, ligação e comandos HDMI foram conferidos em uma **Q77D**; não há garantia para todo modelo ou firmware Tizen.

1. Ligue a TV e conecte-a à mesma rede local do PC. Na TV, ative **Ligar com dispositivo móvel** e **IP Remote** em **Configurações → Todas as configurações → Conexão → Rede → Configurações avançadas** (os nomes podem variar).
2. Selecione **Samsung Tizen (rede)** e use **Buscar TVs Samsung**. Uma única TV é selecionada automaticamente; com várias, escolha a sua na lista. O app salva o IP e o MAC da conexão de rede ativa. Ethernet e Wi-Fi têm MACs diferentes. Também é possível informar os endereços manualmente. Uma TV em espera pode não responder à busca; se nenhuma for encontrada, os dados salvos são mantidos. Iniciar ou testar sem MAC também inicia a busca.
3. Selecione a Samsung conectada como **tela de jogo**. O app lê a porta HDMI dos dados EDID da tela em conexão direta com **HDMI 1–4**. Receptores, adaptadores, dados ausentes ou outra tela selecionada podem impedir a detecção; o app não adivinha a entrada.
4. Use **Testar a TV** e aceite o pedido de autorização na TV. O pareamento fica salvo localmente, criptografado para o usuário Windows conectado neste PC. Copiar os dados para outro usuário ou PC pode exigir novo pareamento.

Nos próximos inícios, o app envia Wake-on-LAN, usa o pareamento salvo para pedir **ligar**, aguarda a TV informar que está ligada e então seleciona e confirma a entrada HDMI detectada. Um valor HDMI memorizado não é prova de que a TV acordou. O launcher só inicia depois que o Windows também confirma modo de vídeo ativo, área de trabalho e tela de jogo primária. Uma falha interrompe o início ou restaura a mesa se as alterações de tela já começaram.

Se a TV em espera sumir do Windows, a tela salva e o modo escolhido continuam selecionados. Com o controle da TV ativado, o app aguarda a volta dessa tela ao ligar a TV. Caso contrário, reconecte-a e atualize as configurações e os dispositivos ou escolha outra tela. O Windows ainda precisa confirmar um modo marcado como salvo.

Escolha 3840 × 2160 a 120 Hz somente se o Windows e a TV oferecerem esse modo. Com dados precisos do driver, 59,94 e 60 Hz são opções distintas. Ajustes antigos com taxa inteira de 120 Hz podem aceitar uma leitura de 119 Hz. Ficar em 60 Hz reprova o teste. Confirme a mudança de imagem em 15 segundos ou o app tentará desfazê-la. Reconecte a tela original se houver restauração pendente.

Para **somente ligar**, deixe o endereço da Samsung vazio e mantenha o MAC preenchido: apenas Wake-on-LAN é enviado, e o teste confirma o envio, não a resposta da TV. Esse modo não seleciona HDMI nem coloca a TV em espera. A TV precisa continuar ligada à energia. Modelos sem os comandos IP Remote necessários podem usar esse modo se tiverem Wake-on-LAN.

Se o DHCP alterar o endereço da TV, o app pode buscar novamente e recuperar a mesma TV pela identidade salva ou pelo MAC ativo. O pareamento continua válido após a mudança de IP, sem substituir silenciosamente por outra TV. Essa recuperação ainda precisa ser conferida em cada rede e modelo. Informe o IPv4 privado da TV com os quatro números separados por pontos. Se mais de um aparelho corresponder, selecione a TV novamente nos ajustes antes de tentar de novo.

Para cada TV identificada, ajuste **Tentativas de despertar pela rede** de 1 a 5 envios de Wake-on-LAN. Em **Tempo por etapa de energia e HDMI**, use o tempo automático ou 5 a 60 segundos para cada verificação de energia e entrada. Se faltar o EDID, selecione HDMI 1–4 em **Entrada do PC nesta TV**. Teste a TV e confira a última etapa informada. O envio do pacote por si só não confirma a imagem.

**Repouso após ativação confirmada** é experimental e vem desligado. A TV precisa informar que está desligada, aceitar o comando de ligar desta sessão, informar que ligou e confirmar o HDMI. Depois de restaurar a mesa em outra tela, o app verifica novamente a identidade, o certificado e a entrada. O teste, o envio isolado de Wake-on-LAN, uma TV já ligada, a mudança de fonte ou a recuperação de uma sessão interrompida deixam a TV ligada. Confira o suporte no firmware da sua Q77D.

### Google TV / Android TV

TVs TCL, Sony, Hisense, Philips e outras com Google TV ou Android TV, via ADB (o protocolo de depuração do Android). Nada para instalar no PC.

1. Na TV: **Configurações → Sistema → Sobre**, aperte **Build do Android TV OS** 7 vezes para liberar as Opções do desenvolvedor.
2. **Configurações → Sistema → Opções do desenvolvedor**: ative **Depuração USB** (em algumas TVs, **Depuração pela rede** / **ADB pela rede**).
3. No Console Mode, escolha *Google TV / Android TV*, informe o IP da TV (Configurações → Rede na TV; reserve esse IP no roteador) e a entrada HDMI do PC.
4. Aperte **Testar agora**. A TV pergunta "Permitir depuração deste computador?": marque **Sempre permitir** e aperte **Permitir**.

A chave ADB deste PC fica guardada criptografada para o seu usuário do Windows (DPAPI), então a TV só pergunta uma vez. Se a pasta de dados for copiada para outro usuário do Windows ou outro PC, a chave não pode ser lida lá: o app cria outra e a TV pergunta "Permitir depuração?" de novo.

Para acordar, o app usa a tecla de despertar do Android e depois a tecla **HDMI 1-4**. Se a sua TV ignorar essa tecla, preencha **Comando da entrada** com qualquer comando de shell do Android que abra a entrada do PC. Se a TV sai da rede em espera, informe o **endereço MAC** para o app mandar Wake-on-LAN antes (a opção "Ligar pela rede" / "Wake on Wi-Fi" da TV precisa estar ativa).

Quando a mesa volta, o **Comando ao voltar ao PC** (opcional) vai primeiro para a TV, por exemplo `input keyevent 3` para a tela inicial dela ou o comando de outra entrada; depois vem a espera, se **Colocar a TV em espera ao restaurar** estiver ligado.

A "Depuração sem fio" com código de pareamento (Android 11+ em celulares) é outro protocolo, com TLS, e não é suportada: use a depuração USB / pela rede.

## Extras opcionais

Ative **Sistema → Extras opcionais → Modo de baixo consumo de recursos** para liberar as capas do Início, o fundo personalizado e os ícones dos blocos quando a janela principal perder o foco durante a sessão. As imagens voltam ao retornar. Depois do primeiro segundo, os dados de hardware do contador são atualizados a cada 3 s. A bateria dos controles é lida a cada minuto durante o jogo e a cada 30 s com um menu em primeiro plano. FPS, tempo de quadro e atalhos mantêm o ritmo normal. A opção vem desativada.

### HDR

Antes de alterar o HDR na sessão, o Console Mode salva o estado inicial e o caminho do dispositivo em `hdr_backup.json`. Se a tela estiver ausente após uma queda, reconecte-a e escolha **Restaurar setup** na bandeja. Telas duplicadas que usam a mesma origem precisam estar no modo estendido para identificar o destino.

Ativa HDR no monitor de foco enquanto o modo console estiver ligado. Ao sair, o estado anterior é restaurado.

### VRR

Quando o Console Mode ativa o VRR do Windows, registra o estado anterior em `vrr_backup.json` antes da alteração. Ao sair ou reabrir, restaura essa preferência e preserva as demais alterações do DirectX. Se o VRR já estiver ligado, nada muda.

O Console Mode pode alterar a opção de VRR do Windows. Para melhor resultado, ligue também VRR / G-SYNC / FreeSync no **painel do driver da GPU** (NVIDIA ou AMD).

### Limite de FPS (RTSS)

Em **Sistema → Extras opcionais**, detecte o RTSS ou confirme a instalação pelo WinGet. Se a instalação falhar, você pode abrir o Guru3D. Depois da instalação manual, escolha **Verificar novamente** ou localize o `RTSS.exe` assinado. Sem `rtss-cli`, o contador continua disponível, mas o limite de FPS fica desativado.

Antes de iniciar, escolha **Sessão → Limite de FPS → Personalizado**, digite um número inteiro positivo e selecione **Salvar**. Cancelar mantém o valor anterior. No perfil do jogo, **Usar o padrão da sessão** mantém o limite da sessão. **Sem limite** desativa o limitador do RTSS durante o jogo.

Se o WinGet levar mais de cinco minutos, as configurações voltarão a ficar disponíveis. Conclua ou cancele a instalação e escolha **Verificar novamente**. Enquanto o WinGet estiver em execução, a verificação não inicia outra instalação nem oferece outro download.

O Console Mode verifica o `rtss-cli` antes de executá-lo. Reinicie o aplicativo para reparar uma cópia danificada com o arquivo incluído no pacote. A cópia anterior fica na pasta `tools` com `.bak-` no nome.

Se o RTSS não conseguir exibir as estatísticas de hardware duas vezes seguidas, o Console Mode pausa as leituras de CPU e GPU. Ele verifica se há espaço no contador em intervalos de até dez segundos. As leituras voltam automaticamente após a primeira gravação bem-sucedida.

Se o limite não voltar, confira o RTSS e escolha **Restaurar setup** na bandeja. O Console Mode mantém `backup_rtss_fps.json` até confirmar o limite e o estado ligado ou desligado do limitador. O app tenta de novo na próxima abertura.

Limita a taxa de quadros global durante o modo console (útil em TV 60 Hz). Exige RTSS instalado e em execução. O limite anterior volta ao sair.

## Limitações

- Layouts multi-monitor variam; em alguns setups a restauração pode precisar de uma nova tentativa pela bandeja
- O Modo Xbox não detecta o fim do fullscreen — restaure manualmente
- O limite de FPS é global (limitação do RTSS), não por tela
- O build WinUI 3 precisa ser compilado no Windows (`net8.0-windows`)

## Solução de problemas

### Não foi possível ler as configurações

Se `config.json` estiver corrompido, o app tenta a cópia anterior em `config.json.bak`. Confira a tela de jogo e confirme de novo antes de jogar. Ao salvar, o app guarda o arquivo danificado como `config.json.invalid-…`. Se as duas cópias falharem, confira os ajustes padrão antes de salvar. Se o arquivo estiver bloqueado, feche o outro editor e recarregue as configurações. Se os ajustes vierem de uma recuperação, o início automático abre a janela principal para revisão. Confira a tela e o iniciador, depois inicie manualmente ou recarregue o arquivo corrigido.

Se outro programa editar ou remover o `config.json`, o Console Mode interrompe a próxima gravação e preserva o arquivo. Fora da sessão, escolha **Sistema → Tela de jogo → Atualizar configurações e dispositivos** para ler as configurações do disco e verificar telas, saídas de áudio e aplicativos disponíveis. O limite do arquivo é 8 MiB.

### O layout da área de trabalho não foi restaurado

Abra o menu da bandeja e escolha **Restaurar setup**. Se o layout ainda estiver errado, escolha **Restaurar setup** novamente depois que o Windows terminar de aplicar a alteração do monitor. Você também pode reabrir a janela pela bandeja e restaurar manualmente.

### O áudio permaneceu na saída anterior

Confira se a saída desejada está disponível no Windows. O Console Mode mantém a saída HDMI selecionada com a TV desligada e tenta novamente durante a sessão. A troca automática prioriza as saídas recém-ativadas. Depois de dez segundos, também pode usar uma saída já ativa com o nome da tela de jogo.

Antes de acordar a TV, o Console Mode salva separadamente as saídas padrão do Windows para console, multimídia e chamadas. Se um dispositivo anterior foi desconectado, reconecte-o e tente restaurar a configuração pela bandeja.

A seleção automática de áudio da TV ignora saídas identificadas pelo nome como alto-falantes de controles. Para ouvir pelo controle, escolha a saída de áudio dele manualmente.

### O controle aparece mas não faz nada (DualSense / DualShock)

Em **Testar controle**, pressione Create e depois △ no mesmo controle. Compare HID nativo e XInput. **0x0020** indica Create/Select e **0x8020** indica os dois botões juntos. Se uma fonte mostrar apenas **0x8000**, experimente outra combinação. Para registrar as mudanças durante a captura e o jogo, inicie o aplicativo com `CONSOLEMODE_CONTROLLER_TRACE=1`. Os atalhos globais ficam suspensos durante o teste.

### HDR ou VRR não mudaram

Confirme se o monitor de foco é compatível com o recurso e se o HDR está ativado no Windows. Para VRR, ative também G-SYNC ou FreeSync no painel de controle da GPU quando aplicável.

## Compilar no Windows

Compile no Windows com o **SDK .NET 8** e um **compilador Inno Setup**. O build restaura os pacotes do Windows App SDK; quem usa os EXEs prontos não precisa instalar separadamente os runtimes do .NET ou Windows App SDK. O [Visual Studio](https://visualstudio.microsoft.com/) é opcional para editar e depurar `ConsoleMode.sln`.

```powershell
# Baixa o rtss-cli e gera o instalador, o EXE portátil e o ZIP portátil
.\build\Publish-ConsoleMode.ps1 -Target All
```

Os três pacotes em `dist` incluem os componentes de execução. O instalador `ConsoleMode-Setup-x64.exe` salva as configurações em `%LOCALAPPDATA%\ConsoleMode`. O EXE portátil `ConsoleMode-Portable-x64.exe` extrai os componentes localmente na primeira execução. Os dois formatos portáteis salvam as configurações em `ConsoleMode_Data` ao lado do executável.

Se o EXE único não abrir, experimente `ConsoleMode-Portable-x64.zip`. Para gerar apenas o ZIP sem o Inno Setup, execute `.\build\Publish-ConsoleMode.ps1 -Target PortableZip`. Extraia o arquivo inteiro e abra `ConsoleMode.exe` na pasta da versão. O atualizador abre a página de versões deste fork para a atualização manual. Encerre a sessão e feche o aplicativo, extraia o pacote novo em outra pasta e copie `ConsoleMode_Data` para lá antes de abrir a nova versão. Mantenha a pasta anterior até conferir as configurações.

Por padrão, o script encontra `dotnet` e um compilador [Inno Setup](https://jrsoftware.org/isinfo.php) instalado (`winget install JRSoftware.InnoSetup`). Para usar ferramentas locais sem instalação global, informe **`-DotnetPath`** e **`-InnoSetupCompiler`**:

```powershell
.\build\Publish-ConsoleMode.ps1 -Target All `
  -DotnetPath 'C:\tools\dotnet\dotnet.exe' `
  -InnoSetupCompiler 'C:\tools\Inno Setup\ISCC.exe'
```

Esses comandos geram arquivos locais. O atualizador consulta as [versões publicadas neste fork](https://github.com/SENTII1337/consolemode/releases).

As versões estáveis só oferecem betas e versões candidatas se você ativar as versões de teste. O atualizador verifica a marcação de pré-lançamento no GitHub e o sufixo da versão. As instalações antigas com o sufixo Samsung podem receber uma versão estável mais recente.

Este fork usa números de versão sem sufixos. Quando houver um pedido de publicação, faça o merge do PR da versão na `main` e use Actions → **Release** → **Run workflow** na `main`. Com **publish** desmarcado, o workflow apenas envia os arquivos como artefatos. Com **publish** marcado, ele cria a tag e publica a versão. O envio de uma tag `v*` também dispara a publicação. Para revisar os arquivos antes da publicação, marque **draft** junto com **publish**. O atualizador ignora rascunhos. Este fork não envia versões para o pacote WinGet do projeto original. A opção **legacy** recebe uma branch e gera os pacotes separados `ConsoleModeLegacy-*.exe`, que o atualizador ignora.

A implementação antiga em PowerShell + WPF (1.2 e anteriores) fica na branch [`legacy`](https://github.com/lippdev/consolemode/tree/legacy) e não é usada pelo app WinUI.

## Inicialização e tarefas em segundo plano

Quando o Console Mode inicia na bandeja, a tela Início só é carregada ao abrir a janela principal pela primeira vez. Você pode usar o menu da sessão sem carregar a tela Início.

A leitura do controle reutiliza seus buffers. A atualização das telas compartilha a enumeração de modos e só grava o cache opcional quando há mudanças. O fundo é carregado ao mostrar a janela principal; a capacidade de despertar pelo controle é consultada ao abrir Sistema → Controle e após ativá-la. Os intervalos de leitura e a recuperação das telas são mantidos. A seleção do controle usa buffers preparados sem alocações a cada consulta. As buscas repetidas reutilizam os dados Steam inalterados e continuam verificando executáveis indisponíveis.

## Controles, iniciadores e sessões Windows na compilação do código

Na aba Sistema, importe um atalho de jogo existente (.lnk). O Console Mode salva o EXE, os argumentos e a pasta de trabalho. Um atalho do Galaxy mantém o comando original. Confira a nuvem e os mods de cada jogo. Nenhum argumento para pular o iniciador é acrescentado automaticamente.

Cada jogo importado tem uma opção de mouse no iniciador. A entrada fica limitada ao iniciador escolhido, ao REDlauncher na pasta do jogo ou à instalação padrão da CDPR por usuário. Ela pausa quando o jogo ou outra janela recebe o foco. O menu da sessão mantém o mouse manual.

Durante uma sessão de console com Steam Big Picture, o mouse automático também aceita as edições Steam instaladas de Cyberpunk 2077 e The Witcher 3 e atalhos GOG/Galaxy compatíveis adicionados ao Steam. A opção fica em Sistema → Controle. Apenas a conta Steam ativa e o jogo em execução são consultados. Desative se o Steam Input já controlar o mouse.

Um único controle Xbox ou PlayStation comanda o cursor. Solte os botões e analógicos após abrir o menu ou reconectar o controle. Em sessões Steam, PS / Guide continua com o Steam. O Console Mode usa o próprio atalho de sessão configurável.

O pipe local da compilação do código é `ConsoleMode.Control.<SID>.<SessionId>`. Use o SID do usuário pretendido e o identificador da sessão do aplicativo. Serviços precisam indicar essa sessão explicitamente. Comandos que alteram o estado retornam `session_inactive` quando a sessão está bloqueada ou desconectada. A versão portátil do código guarda dados em `ConsoleMode_Data/users/<SID>`. Os arquivos originais são preservados e a migração importa apenas arquivos pertencentes ao usuário Windows atual.

O [componente opcional de entrada pelo controle](../tools/ConsoleMode.ControllerAccess/README.md) passou pelos testes de senha e desbloqueio com PIN em uma VM Windows isolada. O analógico e o direcional mantido pressionado movem o cursor, A / ✕ clica, Menu / Options abre o teclado do Windows e B / ○ volta. O aplicativo principal não o instala. USB/Bluetooth nativos antes da entrada e outros equipamentos ainda exigem o [roteiro manual](TESTING.md).

Se a pasta portátil não permitir acesso privado, a compilação do código usa uma pasta por cópia em `%LOCALAPPDATA%/ConsoleModePortable`. O aplicativo mostra a pasta de dados real. Os arquivos compartilhados originais não são apagados.


**Gestos do botão PS / Guide.** Um toque abre o Steam Big Picture na área de trabalho ou mantém a sobreposição do Steam no jogo. Dois toques mostram o Console Mode. Segure por 5 segundos para a sobreposição do Console Mode. As combinações mantêm suas ações.
