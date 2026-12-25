# Console Mode — Windows 10 & 11 · Samsung Tizen · Android TV · Google TV

Transforme seu PC Windows em um **console de jogos** com um clique: foque na TV, desligue as outras telas, mude o áudio e abra a interface de jogos. Saiu do jogo, a mesa volta sozinha.

Este fork de [lippdev/consolemode](https://github.com/lippdev/consolemode), baseado na **1.7.1** original, adiciona busca de TVs Samsung Tizen, confirmação de energia e seleção automática da entrada HDMI do PC.

[English](README.md) · Português (Brasil) · [Español](README.es-ES.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · [Polski](README.pl-PL.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-blue)](docs/GUIDE.pt-BR.md#controle-da-tv)
![Licença](https://img.shields.io/github/license/SENTII1337/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

> Abra os jogos pelo iniciador de sua preferência. Seus perfis e o histórico de partidas ficam em **Sistema → Ao entrar no modo console**.

## Início e atalhos do controle

No **Início**, aperte **A / ✕** num iniciador (ou clique nele) para começar com as verificações de tela. As telas e os ajustes da sessão ficam na aba **Sessão**. O teste de conexão da TV fica em **Sistema → TV** e só roda quando você o solicita. Os atalhos do controle ficam em **Sistema → Controle**.

## Obter este fork

**Release do fork: [1.7.5](https://github.com/SENTII1337/consolemode/releases/tag/v1.7.5).** Escolha o pacote x64:

- **[Instalador EXE](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — instala para o usuário atual do Windows; os ajustes ficam em `%LOCALAPPDATA%\ConsoleMode`.
- **[EXE portátil](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — um EXE; os componentes incluídos são extraídos localmente na primeira execução, e os ajustes ficam em `ConsoleMode_Data` ao lado do EXE.
- **[ZIP portátil x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Extraia todo o arquivo e execute `ConsoleMode.exe`. A atualização deste pacote é manual.
- [Somas de verificação SHA-256](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)

Os três pacotes incluem os runtimes do .NET e do Windows App SDK. O atualizador consulta as [releases deste fork](https://github.com/SENTII1337/consolemode/releases). A [branch com o código-fonte](https://github.com/SENTII1337/consolemode/tree/main) também está disponível.

As [releases do projeto original](https://github.com/lippdev/consolemode/releases/tag/v1.7.1) e `winget install lippdev.ConsoleMode` instalam o aplicativo original, sem estas mudanças do fork.

Para gerar os pacotes, use Windows, SDK .NET 8 e Inno Setup:

```powershell
.\build\Publish-ConsoleMode.ps1
```

Para gerar uma pasta portátil, execute `.\build\Publish-ConsoleMode.ps1 -Target PortableZip`. Essa opção precisa apenas do SDK .NET 8 no Windows. Extraia o ZIP inteiro antes de abrir `ConsoleMode.exe`. O [guia de compilação](docs/GUIDE.pt-BR.md#compilar-no-windows) explica como atualizar a pasta e usar caminhos locais dos compiladores.

Windows 10 ou 11, com [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) ou o app Xbox. O [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) é opcional, para o limite de FPS e o contador de FPS.

Em **Sistema → Extras opcionais**, detecte o RTSS ou confirme a instalação pelo WinGet.

## Configuração inicial e polonês

Na primeira abertura interativa, um assistente de três etapas ajuda a escolher a TV, a tela de jogo e seu modo de vídeo e, por fim, o iniciador e um teste da TV. O layout das telas do Windows só muda ao iniciar uma sessão. Para reabrir, use **Sistema → App → Configuração inicial**.

**Polski** está disponível em todo o app e no instalador. O Windows em polonês ou a escolha desse idioma no instalador o seleciona automaticamente; também é possível escolher em **Sistema → App → Idioma**. O seletor oferece os sete idiomas compatíveis.

## Jogar com o controle

- Use **LB / RB** ou **L1 / R1** para alternar entre **Início**, **Sessão** e **Sistema**. Abra o jogo pelo iniciador escolhido. Em **Sistema**, pressione **X / □** ou **Ctrl+F** para buscar ajustes.
- Edite ou exclua perfis salvos em **Sistema → Ao entrar no modo console → Perfis por jogo**. Para ativar ou consultar o histórico local, abra **Sistema → Ao entrar no modo console → Histórico de partidas**.
- **LB / RB**, **L1 / R1** ou **F2** passam pelas três abas do menu da sessão: **Rápido** (volume, tela, som, FPS, perfil do jogo), **Janelas** e **Ferramentas**. No volume, **◀ ▶** ajustam e **A / ✕** deixa no mudo. **Voltar ao PC** fica embaixo em todas as abas.
- Para cancelar a preparação, use **B / ○** ou **Esc**. Para recuperar a mesa, use **Ctrl+Alt+Shift+R** quando disponível ou escolha **Restaurar setup** na bandeja.

O [guia de uso e recuperação](docs/GUIDE.pt-BR.md) explica o histórico local de partidas, a troca do plano de energia e o repouso experimental da Samsung. Os três vêm desativados.

## Configurar uma Samsung Tizen

> Samsung e Android TV guardam endereços de Wake-on-LAN separados. Se você já usa Android TV, deixe o controle da Samsung desmarcado no assistente para manter essa configuração.

1. Ligue a TV, conecte o PC por **HDMI** e mantenha os dois na mesma rede local. Na TV, ative **Ligar com dispositivo móvel** e **IP Remote** em **Configurações → Todas as configurações → Conexão → Rede → Configurações avançadas** (os nomes podem variar).
2. Escolha a Samsung como **tela de jogo**. Em **Sistema → TV**, selecione **Samsung Tizen (rede)**.
3. Use **Buscar TVs Samsung**. O app preenche o IP e o MAC ativo; com várias TVs, escolha a sua. Mantenha os endereços salvos para os próximos inícios a partir da espera.
4. Use **Testar a TV** e aceite a autorização com o controle remoto da TV. O pareamento fica salvo localmente, criptografado para seu usuário Windows.
5. Inicie uma sessão. O app envia Wake-on-LAN, solicita explicitamente que a TV ligue, aguarda a confirmação e só então detecta e seleciona o HDMI do PC antes de preparar as telas Windows e o launcher.

A rede local leva os comandos de controle da TV; **imagem e áudio passam pelo HDMI**. A detecção de entrada usa o EDID numa conexão direta às portas **HDMI 1–4**. Receivers, adaptadores ou dados ausentes podem impedir a detecção. Testes do protocolo na Q77D confirmaram energia e seleção HDMI; não há garantia para todo modelo ou firmware Tizen. Falha na preparação da TV ou tela de jogo indisponível interrompe o início e restaura alterações nas telas.

Para **somente ligar**, mantenha o MAC e deixe o endereço Samsung vazio. Esse modo envia o sinal sem confirmar a resposta da TV nem selecionar HDMI. Em **Sistema → TV**, escolha por TV as tentativas, o tempo de confirmação e a entrada HDMI. O repouso experimental exige que a sessão tenha acordado a mesma TV, confirmado a entrada e restaurado a mesa em outra tela. Veja o [guia completo da TV](docs/GUIDE.pt-BR.md#controle-da-tv).

Se o DHCP alterar o endereço da TV, o app pode buscar novamente e recuperar a mesma TV pela identidade salva ou pelo MAC ativo. O pareamento continua válido após a mudança de IP, sem substituir silenciosamente por outra TV. Essa recuperação ainda precisa ser conferida em cada rede e modelo.

## Abrir o menu primeiro e depois jogar na TV

1. Se quiser abrir o Início em tela cheia, defina um atalho separado em **Sistema → Controle** e escolha **Abrir menu do Console Mode** como ação do botão Home.
2. Por padrão, PS / Xbox Guide fica livre para o Steam durante a partida. Se você atribuir esse botão, **Guide button focuses Steam** também pode abrir o Steam. Troque a combinação se os dois responderem.
3. Na Home, selecione **Menu do Console Mode**. O app prepara a TV e move seu próprio menu para ela em tela cheia, sem abrir um iniciador externo ainda.
4. Escolha Steam Big Picture, Playnite, Xbox ou um app personalizado e use **Abrir iniciador selecionado**. Fechar Big Picture, Playnite ou o app acompanhado volta ao menu do Console Mode na TV, mantendo a sessão ativa.

**Voltar ao PC** restaura a mesa e devolve a janela do Console Mode ao estado anterior no desktop. Escolher Steam, Playnite ou outro iniciador diretamente mantém o início direto original; abrir primeiro o menu é opcional.

Com a ação Home configurada para mostrar o menu e o atalho definido, fechar a janela principal pelo **X** mantém o Console Mode na bandeja; PS / Xbox pode abri-la novamente. **Sair** no menu da bandeja fecha o app por completo.

## Notificações do Windows e ajustes opcionais do instalador

**Silenciar notificações ao jogar** vem ligado nos ajustes de Sistema. Nas versões compatíveis do Windows, o modo silencioso só começa depois que a tela de jogo estiver pronta e a confirmação dela tiver sucesso. Voltar ao PC restaura o estado anterior; a recuperação também trata sessões interrompidas. Um perfil de notificações diferente escolhido manualmente durante a sessão é preservado. Alarmes do Windows ainda podem aparecer.

O instalador oferece duas opções separadas e desmarcadas: ocultar perguntas de acesso do firewall em redes privadas/públicas e desativar o UAC em todo o Windows. Somente escolhas explícitas pedem uma autorização de administrador para o conjunto. As opções não ficam memorizadas para reinstalação e atualizações silenciosas sempre as ignoram. Ocultar perguntas mantém o firewall e suas regras, sem conceder acesso à rede. Desativar o UAC reduz a proteção e exige reinicialização manual. O instalador nunca força uma reinicialização; desinstalar o Console Mode mantém esses ajustes do Windows como escolhidos.

## Voltar ao jogo

Segure **Create + △** ou **View/Select + Y** por **1 segundo** para abrir o painel compacto. Solte e repita para fechá-lo. **○ / B / Esc** volta um nível e, na raiz, devolve o foco à janela anterior do jogo se ainda existir. A sessão continua ativa.

O jogo ou o Steam também pode receber os botões. O painel não abre se o aplicativo detectar a sobreposição do Steam em primeiro plano. Não há garantia de entrada exclusiva, pausa ou visibilidade em tela cheia exclusiva. Experimente o modo sem bordas ou outro atalho.

## Voltar ao PC

Escolha **Voltar ao PC** no Console Mode ou clique com o botão direito no ícone da bandeja e escolha **Restaurar setup**. Sair de uma sessão iniciada diretamente no Steam Big Picture ou Playnite também restaura a mesa. Para usar um atalho do controle, configure antes **Sistema → Controle → Atalho do controle para voltar ao PC** (por exemplo **Start + Select**, por um segundo); ele não vem ligado.

## Como funciona

1. Escolha a tela de jogo e o que fazer com as outras telas. O Windows aplica essas escolhas ao iniciar a sessão.
2. Selecione um iniciador no **Início**, ou use o atalho de 1 clique na Área de Trabalho. Na primeira vez numa tela nova, a TV pergunta "Está vendo esta tela?" e desfaz tudo sozinha se ninguém responder.
3. Use **Voltar ao PC** para restaurar telas, áudio e resolução. Fechar Big Picture ou Playnite iniciado diretamente também restaura; em sessões do Menu do Console Mode, volta ao menu na TV.

Prefere o sofá? Com o app na bandeja, segure o seu atalho do controle e ele começa dali.

Em perfis novos, o atalho do painel só funciona na sessão. Após uma atualização, se o menu estiver sem atalho, o aplicativo oferece a combinação uma vez. Suas escolhas são mantidas. Defina ou remova atalhos em **Sistema → Controle**. O aplicativo avisa sobre conflitos. **Select + X / Create + □** abre a Visão de Tarefas por padrão.

**Gestos do botão PS / Guide.** Um toque abre o Steam Big Picture na área de trabalho ou mantém a sobreposição do Steam no jogo. Dois toques mostram o Console Mode. Segure por 5 segundos para a sobreposição do Console Mode. As combinações mantêm suas ações. Para atribuir outra ação ao botão Home, primeiro desative **Gestos do botão PS / Guide** em **Sistema → Controle**.

Após a atualização, desative **Menu da sessão fora do modo console** para usar o atalho só na sessão. Se PS ou Xbox Guide estiver atribuído a Home, escolha **Ação do botão Home → Iniciar sessão do console** para iniciar a sessão pela área de trabalho e deixar o botão livre para o Steam durante o jogo.

| Atalho no controle | Faz | Sugestão |
|---|---|---|
| Segurar o seu atalho de **abrir** | Entra no modo console a partir da bandeja | **Home** (Xbox / PS) com os gestos desativados |
| Segurar o seu atalho do **menu** | Painel rápido, volume e volta ao jogo | **Select + Y** (Create + △) |
| Segurar o seu atalho de **voltar ao PC** | Volta para o PC | **Start + Select** (Options + Create) |

## Recursos

- Esconde as outras telas **desconectando**, com **cortinas pretas** ou por **DDC/CI**, tudo pelas APIs do próprio Windows: nenhuma ferramenta de terceiros para telas ou áudio vem embutida
- **Resolução e Hz** por tela, **HDR**, **VRR** e **limite de FPS** (RTSS) enquanto você joga
- **Contador de FPS** sobre o jogo (RTSS) num card em três tamanhos: apenas FPS, compacto (uso de CPU, GPU e RAM), detalhado (clocks, temperatura da GPU e memória) ou do seu jeito
- **Sistema → Extras opcionais → Modo de baixo consumo de recursos** libera as imagens do Início em segundo plano e atualiza os dados de hardware a cada 3 s. FPS, tempo de quadro e atalhos do controle mantêm o ritmo normal.
- O áudio vai para a TV (ou qualquer saída) e volta depois
- [Controle da TV pela rede](docs/GUIDE.pt-BR.md#controle-da-tv): Samsung Tizen com busca de TVs, confirmação de energia e seleção automática de HDMI; Google TV / Android TV com comandos opcionais e espera ao voltar ao PC
- Abre **Steam Big Picture**, **Playnite em tela cheia** ou o **Modo Xbox**, e manda a Steam para a bandeja ao voltar ao PC
- **Menu da sessão** sobre o jogo: troque ou feche as janelas abertas, mude volume, resolução, áudio, FPS e HDR, esconda o cursor do mouse ou mova-o com o controle e navegue pelos seus arquivos com o [ControlFS](https://github.com/nextestudios/ControlFS) e pela web com o [JoyChromium](https://github.com/lippdev/joychromium)
- Uma interface no estilo dos consoles, feita para a TV, que também funciona com mouse e teclado (tela cheia, controles Xbox e PlayStation, abas no LB/RB, um papel de parede próprio ou as capas da sua Steam como plano de fundo), com um tour guiado na primeira vez que você abre
- **Seus aplicativos** como iniciadores: qualquer `.exe` (RetroArch, outro launcher…) entra na lista do Início
- **Perfis por jogo** para jogos da Steam e aplicativos personalizados com processo indicado, incluindo jogos abertos pelo Epic Games Launcher. Salve resolução, HDR, limite de FPS e áudio no menu da sessão. A bateria do controle também aparece na tela.
- Devolve os **ícones da área de trabalho** e o **ponteiro do mouse** ao lugar, pode deixar o controle **acordar o PC** e restaura a mesa na próxima abertura se uma sessão for interrompida
- Automação com os links `consolemode://start` / `stop` / `menu` (Stream Deck, scripts) e uma [API de controle local](docs/GUIDE.pt-BR.md#api-de-controle-local)
- Português, inglês, espanhol, alemão, francês, russo e polonês

## Novidades da 1.7.5

- **Início, Sessão e Sistema** são as três abas principais. A busca fica acima das categorias de ajustes. Os perfis de jogo e o histórico foram preservados após a remoção da Biblioteca.
- **PS / Guide** abre o Steam com um toque e a janela principal do Console Mode com dois. Segure por cinco segundos para abrir a sobreposição do Console Mode. Durante o jogo, um toque continua com o Steam.
- **A leitura do controle** reutiliza buffers e dados dos atalhos do Steam. O teclado na tela respeita a posição do cursor e a seleção de texto.
- **As contas do Windows** têm perfis portáteis separados. Bloquear o computador ou trocar de usuário pausa os atalhos e o mouse pelo controle.

[Notas completas](CHANGELOG.md#175)

## Novidades da 1.7.4

- Os **ajustes rápidos** abrem mais depressa porque as listas de modos de vídeo e saídas de áudio só são montadas ao abrir cada opção. As dicas acompanham o tipo de controle e a descrição da bateria acompanha o idioma.
- Os **perfis de jogo** preservam limites personalizados de FPS. **Sem limite** suspende o limitador do RTSS durante o jogo e restaura o limite anterior ao sair.
- As **configurações de tela e TV** preservam a escolha feita ao desconectar uma tela. Samsung e Android TV guardam endereços de ativação separados. Desconectar a unidade do Playnite portátil mantém o iniciador escolhido.
- As **atualizações** mostram a versão disponível no canal escolhido. Os ajustes de inicialização e da Game Bar refletem o estado aceito pelo Windows.

[Notas completas](CHANGELOG.md#174)

## Novidades da 1.7.3

- Segure **Create + △** ou **View/Select + Y** por um segundo para abrir o painel compacto sobre o jogo. Perfis existentes sem atalho recebem uma oferta única.
- Salve as opções de tela, áudio e FPS do jogo aberto pelo menu da sessão. Gerencie os perfis e o histórico local em **Sistema**.
- O diagnóstico separa a entrada nativa do DualSense da entrada XInput. As opções de ativação mostram quais dispositivos o Windows permite configurar.

Veja o [histórico completo](CHANGELOG.md#173).

## Novidades da 1.7.2

- **Configuração do RTSS** — Em **Sistema → Extras opcionais**, detecte ou inicie o RivaTuner Statistics Server. Se ele estiver ausente, confirme a instalação pelo WinGet ou use o link do Guru3D quando o pacote estiver indisponível.
- **Menor consumo em segundo plano** — O modo de baixo consumo libera imagens inativas da tela inicial e consulta o hardware com menos frequência. A medição de FPS e os atalhos do controle mantêm o ritmo normal.
- **Recuperação de tela** — Os launchers acompanham a tela selecionada quando o Windows altera a numeração. Se a TV desconectar, abra o menu da sessão em outra tela para restaurar a área de trabalho.
- **Atualizações** — O Console Mode consulta [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases) e recusa redirecionamentos da lista de versões.

Veja o [histórico completo](CHANGELOG.md).

## Novidades da 1.7.1

- **O controle de Google TV e Android TV voltou:** ligue a TV e troque para a entrada do PC ao iniciar a sessão. Ao voltar, você pode executar um comando antes de colocar a TV em espera.
- **Oculte os ícones da área de trabalho durante a sessão:** o app restaura a visibilidade anterior ao voltar ao PC.
- **Melhorias nos controles:** leitura de bateria pelo Windows para controles Bluetooth quando disponível, suporte a botões centrais HID e mais detalhes em **Testar controle**.
- **Correções na sessão:** a seleção do iniciador é mantida ao trocar de aba, conectar um controle volta a iniciar a sessão com o app na bandeja e os modos de TV a 59 e 59,94 Hz são tratados corretamente.

## Novidades da 1.7.0

- **Uma interface só, com cara de console:** seus iniciadores numa fileira com os logos oficiais, a fonte Inter, o fundo Aurora, uma abertura com som e um tour guiado na primeira vez. Funciona com controle, mouse e teclado; a interface Desktop continua no Legacy
- **Seus aplicativos no Início:** adicione qualquer `.exe` pelo **+**, quantos quiser, e tire um deles pelo próprio bloco
- **Perfis por jogo:** cada jogo da Steam lembra a própria resolução, HDR, limite de FPS e áudio, salvos pelo menu da sessão
- **Menu da sessão em qualquer lugar:** o atalho do menu abre sem iniciar uma sessão, para usar o PC do sofá, e um atalho novo abre a visão de tarefas do Windows
- **JoyChromium no menu da sessão:** o navegador para a TV que se usa com o controle abre por cima do jogo e se instala por ali mesmo se faltar
- **A mesa volta inteira:** os ícones da área de trabalho e o ponteiro do mouse voltam ao lugar e, se o app ou o PC cair no meio da sessão, a próxima abertura restaura tudo
- **Acordar o PC pelo controle**, a bateria do controle na tela e a mesma cara em qualquer escala do Windows, de 1080p a 4K
- **Console Mode Legacy** estreou na 1.7.0 para quem prefere a interface antiga

## Novidades da 1.6

- **Interface Console redesenhada:** abas Início, Sessão e Sistema no LB/RB, blocos das telas, as capas da sua Steam como plano de fundo e sons da interface
- **Menu da sessão como o overlay do Steam:** tela cheia sobre o jogo, com as janelas abertas no meio (um Alt+Tab para o controle)
- **Explorador de arquivos embutido:** o ControlFS abre pelo menu da sessão, e é instalado dali mesmo se faltar
- **Contador de FPS** sobre o jogo pelo RTSS, com os estilos Compacto, Detalhado e Personalizado
- **Seus atalhos, seus botões:** escolha os botões do controle que abrem o Console Mode, o menu da sessão e a volta ao PC
- **Só código do projeto:** telas e áudio pelas APIs do Windows, sem as ferramentas da NirSoft
- A Steam vai para a bandeja ao voltar ao PC, o layout da mesa volta idêntico (monitores em retrato também) e o Playnite demorando para abrir não encerra mais a sessão


## Mais

- [Guia](docs/GUIDE.pt-BR.md): modos e restauração, API de controle, HDR/VRR/FPS, solução de problemas, compilar
- **Feedback:** Sistema → Atalho, ajuda e dados → Enviar feedback no app, ou [este formulário](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). Uma ⭐ ajuda outros jogadores de sofá a encontrar o projeto.
- **Traduções:** corrija um texto ou traga o seu idioma pelo [guia de tradução](docs/TRANSLATING.md) (em inglês); não precisa de Windows.
- As versões ainda não são assinadas, então o Windows SmartScreen ou um antivírus pode avisar sobre o download; o código está todo aqui.

Licença [GNU Affero General Public License v3.0 only](LICENSE) · [Avisos de terceiros](THIRD_PARTY_NOTICES.md) · [Política de assinatura de código](docs/CODE_SIGNING.md)

## Inicialização e tarefas em segundo plano

Quando o Console Mode inicia na bandeja, a tela Início só é carregada ao abrir a janela principal pela primeira vez. Você pode usar o menu da sessão sem carregar a tela Início.

A leitura do controle reutiliza os buffers. A atualização das telas consulta os modos uma vez por monitor e só salva as listas alteradas. As imagens do Início são carregadas ao abrir a janela. A verificação do suporte ao despertar pelo controle ocorre ao abrir **Sistema → Controle** e após ativar a função. Os [testes de desempenho](docs/PERFORMANCE.md) cobrem leituras, alocações e o modo de baixo consumo de recursos. A seleção do controle usa buffers preparados sem alocações a cada consulta. As buscas repetidas reutilizam os dados Steam inalterados e continuam verificando executáveis indisponíveis.

## Controles e entrada no Windows

Em uma sessão do Steam Big Picture, o Console Mode pode ativar o mouse pelo controle para atalhos GOG compatíveis e para o REDlauncher das edições Steam de Cyberpunk 2077 e The Witcher 3. Ainda faltam testes dos gestos PS / Guide com controles físicos e do foco do iniciador.

O componente opcional de entrada no Windows é separado dos pacotes acima. Os testes de senha e PIN passaram em uma máquina virtual. A conexão do controle físico antes da entrada ainda precisa ser verificada. Consulte o [guia](docs/GUIDE.pt-BR.md) e as [notas do componente](tools/ConsoleMode.ControllerAccess/README.md).
