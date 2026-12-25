# Console Mode — fork pour Samsung Tizen

Ce fork de [Console Mode, créé par lippdev](https://github.com/lippdev/consolemode), ajoute la recherche de TV Samsung Tizen, l’allumage confirmé et la sélection automatique du HDMI du PC. La paternité et la licence du projet original sont conservées.

Transformez votre PC Windows en **console de jeu** en un clic : la TV passe au premier plan, les autres écrans s'éteignent, le son bascule et votre interface de jeu se lance. Quittez le jeu et votre bureau revient tout seul.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · [Español](README.es-ES.md) · [Deutsch](README.de-DE.md) · Français · [Русский](README.ru-RU.md) · [Polski](README.pl-PL.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](docs/GUIDE.fr-FR.md#samsung-tizen-réseau)
![License](https://img.shields.io/github/license/SENTII1337/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

> Ouvrez les jeux avec votre lanceur habituel. Retrouvez vos profils et votre historique de jeu dans **Système → À l'entrée en mode console**.

## Accueil et raccourcis de la manette

Sur l’**Accueil**, appuyez sur **A / ✕** sur un lanceur (ou cliquez dessus) pour lancer la session avec les vérifications habituelles de l’écran. Les écrans et les réglages de la session se trouvent dans l’onglet **Session**. Le test de connexion du téléviseur dans **Système → TV** ne s’exécute qu’à votre demande. Les raccourcis de la manette sont dans **Système → Manette**.

## Téléchargement

Téléchargez ce fork avec l’intégration Samsung Tizen :

- **[Installateur EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — conserve les paramètres dans `%LOCALAPPDATA%\ConsoleMode`.
- **[EXE portable x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — extrait ses composants localement au premier lancement et conserve les paramètres dans `ConsoleMode_Data` à côté de l’EXE.
- **[ZIP portable x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Décompressez toute l’archive et lancez `ConsoleMode.exe`. La mise à jour de ce paquet est manuelle.
- [Sommes de contrôle SHA-256](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)

Les trois paquets incluent les runtimes .NET et Windows App SDK. Le programme de mise à jour consulte les [releases de ce fork](https://github.com/SENTII1337/consolemode/releases). Le [code source](https://github.com/SENTII1337/consolemode/tree/main) et le [guide de compilation Windows](docs/GUIDE.md#build-from-source-windows) (en anglais) restent disponibles.

Les [releases originales de lippdev](https://github.com/lippdev/consolemode/releases/latest) et `winget install lippdev.ConsoleMode` installent le projet original sans ces modifications du fork.

Windows 10 ou 11, plus [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) ou l’application Xbox. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) est facultatif, pour la limite de FPS et le compteur de FPS.

Dans **Système → Options supplémentaires**, détectez RTSS ou confirmez son installation avec WinGet.

## Configuration initiale et polonais

À la première ouverture interactive, un assistant propose trois étapes : TV, écran de jeu et mode vidéo, puis lanceur avec test de la TV. Le bureau Windows ne change qu’au démarrage d’une session. Pour relancer l’assistant : **Système → Application → Configuration initiale**.

L’application et l’installateur proposent **Polski**. Un Windows polonais ou ce choix dans l’installateur le sélectionne automatiquement ; vous pouvez aussi le choisir dans **Système → Application → Langue**. Sept langues sont disponibles.

## Jouer à la manette

- Passez de **Accueil** à **Session** puis à **Système** avec **LB / RB** ou **L1 / R1**. Démarrez votre jeu dans le lanceur choisi. Dans **Système**, appuyez sur **X / □** ou **Ctrl+F** pour rechercher un réglage.
- Modifiez ou supprimez les profils enregistrés dans **Système → À l'entrée en mode console → Profils par jeu**. Pour activer ou consulter l’historique local, ouvrez **Système → À l'entrée en mode console → Historique de jeu**.
- **LB / RB**, **L1 / R1** ou **F2** parcourent les trois onglets du menu de session : **Rapide** (volume, écran, son, FPS, profil du jeu), **Fenêtres** et **Outils**. Sur le volume, **◀ ▶** le modifient et **A / ✕** le coupe. **Retour au PC** reste en bas de chaque onglet.
- Les réglages rapides vérifient la disponibilité des modes d’affichage et des sorties audio. Ouvrez chaque option pour afficher la liste à jour. Si vous débranchez le téléviseur ou le casque, vérifiez le périphérique choisi avant de confirmer.
- Les indications des touches s’adaptent au passage d’une manette Xbox à une manette PlayStation et inversement. La description de la batterie suit la langue choisie.
- Confirmez votre limite de FPS avec **Enregistrer**. Dans le profil du jeu, **Aucune limite** suspend la limite de RTSS jusqu’à la fermeture du jeu.
- Annulez la préparation avec **B / ○** ou **Échap**. Pour restaurer le bureau, utilisez **Ctrl+Alt+Maj+R** si disponible ou choisissez **Restaurer la configuration** dans la zone de notification.

Le [guide d’utilisation et de récupération](docs/GUIDE.fr-FR.md) décrit l’historique local, le changement de mode d’alimentation et la veille expérimentale Samsung. Ces trois options sont désactivées par défaut.

## Samsung Tizen

> Samsung et Android TV conservent des adresses Wake-on-LAN distinctes. Si vous utilisez déjà Android TV, laissez la commande du téléviseur Samsung décochée dans l’assistant pour conserver votre configuration.

1. Pour la première configuration, allumez la TV et connectez le PC et la TV au même réseau local. Activez **Allumer avec un appareil mobile (Power On with Mobile)** et **IP Remote** dans Paramètres → Tous les paramètres → Connexion → Réseau → Paramètres experts (les noms peuvent varier).
2. Choisissez la Samsung connectée comme **écran de jeu**, puis **Samsung Tizen (réseau)** dans **Système → TV**.
3. Lancez **Rechercher les TV Samsung** : l’IP et le MAC de la connexion active sont renseignés. Si plusieurs TV apparaissent, choisissez la vôtre ; les adresses peuvent aussi être saisies manuellement.
4. Lancez le **test de la TV** et acceptez l’autorisation sur son écran. L’appairage est enregistré et chiffré pour cet utilisateur Windows sur ce PC ; une seule autorisation suffit normalement.

À la session suivante, l’application envoie Wake-on-LAN, demande l’allumage via IP Remote, attend sa confirmation et sélectionne l’entrée HDMI détectée. **L’image et le son passent par le câble HDMI ; le réseau local sert uniquement à contrôler la TV.** Le port est lu dans les données EDID pour les connexions directes à HDMI 1–4 ; récepteurs, adaptateurs ou données manquantes peuvent empêcher la détection.

La compatibilité dépend des fonctions locales proposées par le modèle et son micrologiciel. Le protocole a été vérifié avec une **Samsung Q77D** ; la recherche, l’allumage et le choix HDMI ne sont pas garantis pour tous les modèles Tizen. En cas d’échec, les écrans du bureau restent disponibles ou sont restaurés si des changements ont déjà commencé. Dans **Système → TV**, réglez les tentatives de réveil, le délai de confirmation et l’entrée HDMI pour chaque TV. La veille expérimentale exige que la session ait réveillé cette TV, confirmé son entrée et restauré le bureau sur un autre écran. [Configuration et limites](docs/GUIDE.fr-FR.md#contrôle-de-la-tv).

## Comment ça marche

1. Choisissez l’écran de jeu et le comportement des autres écrans. Windows applique ces réglages au démarrage de la session.
2. Sélectionnez un lanceur sur l’**Accueil**, ou utilisez le raccourci en un clic sur le Bureau. La première fois sur un nouvel écran, la TV demande « Voyez-vous cet écran ? » et revient en arrière toute seule si personne ne répond.
3. **Retour au PC** restaure écrans, son et résolution. Fermer Big Picture ou Playnite lancé directement les restaure aussi ; une session Menu Console Mode revient plutôt au menu sur la TV.

Plutôt canapé ? Avec l'application dans la zone de notification, maintenez votre raccourci manette et elle démarre depuis là.

Pour les nouveaux profils, le raccourci du panneau fonctionne uniquement en session. Après une mise à jour, la combinaison est proposée une fois si le menu n’a pas de raccourci. Vos affectations sont conservées. Modifiez ou supprimez les raccourcis dans **Système → Manette**. Les conflits sont signalés. **Select + X / Create + □** ouvre par défaut la vue des tâches.

**Gestes du bouton PS / Guide.** Un appui ouvre Steam Big Picture sur le bureau ou conserve la superposition Steam en jeu. Deux appuis affichent Console Mode. Maintenez 5 secondes pour sa superposition. Les combinaisons conservent leurs actions. Pour attribuer une autre action au bouton d’accueil, désactivez d’abord **Gestes du bouton PS / Guide** dans **Système → Manette**.

Après la mise à jour, désactivez **Menu de session hors du mode console** pour limiter le raccourci aux sessions. Si PS ou Xbox Guide est associé à Home, choisissez **Action du bouton Home → Démarrer une session console** pour lancer la session depuis le bureau et laisser la touche disponible pour Steam pendant la partie.

| Raccourci manette | Action | Suggestion |
|---|---|---|
| Maintenir le raccourci **d'ouverture** | Entrer en mode console depuis la zone de notification | **Home** (Xbox / PS) si les gestes sont désactivés |
| Maintenir le raccourci **du menu** | Panneau rapide, volume et retour au jeu | **Select + Y** (Create + △) |
| Maintenir le raccourci **de retour au PC** | Retour au PC | **Start + Select** (Options + Create) |

Si DHCP change l’adresse de la TV, l’application peut rechercher et retrouver la même TV grâce à son identité enregistrée ou son MAC actif. L’appairage est conservé après un changement d’IP ; aucune autre TV n’est choisie silencieusement. Cette récupération doit encore être vérifiée pour chaque réseau et modèle.

## Ouvrir le menu avant de jouer sur la TV

1. Pour ouvrir l’accueil en plein écran, vous pouvez définir un raccourci distinct dans **Système → Manette** et choisir **Ouvrir le menu Console Mode** comme action du bouton Home.
2. Par défaut, PS / Xbox Guide reste disponible pour Steam pendant la partie. Si vous lui attribuez une action, **Guide button focuses Steam** peut aussi ouvrir Steam. Changez de combinaison si les deux réagissent.
3. Sur Accueil, sélectionnez **Menu Console Mode**. L’application prépare la TV et y déplace son propre menu en plein écran, sans encore ouvrir de lanceur externe.
4. Choisissez Steam Big Picture, Playnite, Xbox ou une application et appuyez sur **Ouvrir le lanceur sélectionné**. Fermer Big Picture, Playnite ou l’application surveillée ramène au menu Console Mode sur la TV, en gardant la session active.

**Retour au PC** restaure le bureau et la fenêtre Console Mode dans son état précédent. Choisir directement Steam, Playnite ou un autre lanceur conserve le démarrage direct d’origine ; le passage par le menu est facultatif.

Si l’action Home affiche le menu et que son raccourci est configuré, fermer la fenêtre principale avec **X** conserve Console Mode dans la zone de notification ; PS / Xbox peut alors la rouvrir. **Quitter** dans le menu de cette icône ferme complètement l’application.

## Notifications Windows et options facultatives de l’installateur

**Couper les notifications pendant le jeu** est activé par défaut dans les paramètres Système. Sur les versions compatibles de Windows, le mode silencieux commence après la préparation de l’écran de jeu et la confirmation de son image. Le retour au PC rétablit l’état précédent ; la récupération traite aussi les sessions interrompues. Un autre profil de notifications choisi manuellement pendant la session est conservé. Les alarmes Windows peuvent toujours apparaître.

L’installateur propose deux options distinctes et décochées : masquer les demandes d’accès du pare-feu sur les réseaux privés/publics et désactiver l’UAC dans tout Windows. Seules les options explicitement choisies demandent une autorisation administrateur commune. Elles ne sont pas mémorisées lors d’une réinstallation et sont toujours ignorées pendant les mises à jour silencieuses. Masquer les demandes conserve le pare-feu et ses règles, sans autoriser l’accès réseau. Désactiver l’UAC réduit la protection et nécessite un redémarrage manuel. L’installateur ne force jamais un redémarrage ; désinstaller Console Mode conserve ces paramètres Windows.

## Revenir au jeu

Maintenez **Create + △** ou **View/Select + Y** pendant **1 seconde** pour ouvrir le petit panneau. Relâchez puis répétez pour le fermer. **○ / B / Échap** remonte d’un niveau puis redonne la main à la fenêtre précédente du jeu si elle existe encore. La session reste active.

Le jeu ou Steam peut aussi recevoir les commandes. Si la superposition Steam est détectée au premier plan, le panneau reste fermé. L’exclusivité des entrées, la mise en pause et la visibilité en plein écran exclusif ne sont pas garanties. Essayez le mode sans bordure ou un autre raccourci.

## Revenir au PC

Appuyez sur **Retour au PC (Back to the PC)** dans Console Mode ou choisissez **Restaurer la configuration (Restore setup)** dans le menu de son icône près de l’horloge Windows. Quitter une session Steam Big Picture ou Playnite démarrée directement restaure aussi les écrans, le son et la résolution.

Le raccourci manette pour revenir au PC fonctionne seulement après sa configuration dans **Système → Manette**. Vous pouvez par exemple affecter **Start + Select** et le maintenir une seconde ; ce raccourci n’est pas actif par défaut.

## Fonctionnalités

- Masquer les autres écrans en les **déconnectant**, avec des **écrans noirs** ou par **DDC/CI**, uniquement avec les API de Windows : aucun outil tiers d'affichage ou de son n'est inclus
- **Résolution et fréquence** par écran, **HDR**, **VRR** et **limite de FPS** (RTSS) pendant que vous jouez
- **Compteur de FPS** par-dessus le jeu (RTSS) sur une carte en trois tailles : FPS seulement, compact (utilisation CPU, GPU et RAM), détaillé (fréquences, température et mémoire du GPU) ou votre propre disposition
- **Système → Options supplémentaires → Économie de ressources** libère les images de l’accueil en arrière-plan et actualise les données matérielles toutes les 3 s. Les FPS, le temps par image et les raccourcis gardent leur rythme habituel.
- **Profils par jeu** pour Steam et les processus de jeu indiqués manuellement, y compris via Epic Games Launcher. Enregistrez la résolution, le HDR, la limite de FPS et le son dans le menu de session.
- Le son passe sur la TV (ou n'importe quelle sortie) et revient ensuite
- [Contrôle de la TV par le réseau](docs/GUIDE.fr-FR.md#contrôle-de-la-tv) : Samsung Tizen avec recherche de TV, confirmation d’allumage et choix automatique de HDMI ; Google TV / Android TV avec commandes facultatives et veille au retour sur le PC
- Lance **Steam Big Picture**, **Playnite en plein écran** ou le mode **Xbox**, et réduit Steam dans la zone de notification quand vous revenez au PC
- **Menu de session** par-dessus le jeu : changer de fenêtre ou fermer les fenêtres ouvertes, régler le volume, la résolution, le son, les FPS et le HDR, masquer le pointeur de la souris ou le piloter à la manette, et parcourir vos fichiers avec [ControlFS](https://github.com/nextestudios/ControlFS) et le Web avec [JoyChromium](https://github.com/lippdev/joychromium)
- Une interface façon console, pensée pour la TV, qui marche aussi à la souris et au clavier (plein écran, manettes Xbox et PlayStation, onglets sur LB/RB, un fond d’écran maison ou vos jaquettes Steam en fond), avec une visite guidée à la première ouverture
- Automatisation avec les liens `consolemode://start` / `stop` / `menu` (Stream Deck, scripts) et une [API de contrôle local](docs/GUIDE.fr-FR.md#api-de-contrôle-local)
- Anglais, portugais, espagnol, allemand, français, russe et polonais

Les nouveautés de chaque version sont dans le [CHANGELOG.en-US.md](CHANGELOG.en-US.md) (en anglais).

## Plus

- [Guide](docs/GUIDE.fr-FR.md) : modes et restauration, API de contrôle, HDR/VRR/FPS, dépannage
- **Commentaires :** le bouton « Envoyer des commentaires » à côté des Paramètres dans l'application, ou [ce formulaire](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). Une ⭐ aide d'autres joueurs de canapé à trouver le projet.
- Les versions ne sont pas encore signées numériquement, donc Windows SmartScreen ou un antivirus peut afficher un avertissement au téléchargement ; tout le code source est ici.
- **Aider à traduire :** voir [docs/TRANSLATING.md](docs/TRANSLATING.md) (en anglais).

[GNU Affero General Public License v3.0 uniquement](LICENSE) · [Mentions des logiciels tiers](THIRD_PARTY_NOTICES.md) · [Politique de signature du code](docs/CODE_SIGNING.md)

*Cette page est une traduction du README en anglais. En cas de différence, c'est la version anglaise qui fait foi.*

## Démarrage et tâches en arrière-plan

Si Console Mode démarre dans la zone de notification, l’écran d’accueil se charge à la première ouverture de la fenêtre principale. Le menu de session reste accessible sans charger l’accueil.

La lecture de la manette réutilise ses tampons. Le rafraîchissement des écrans partage la lecture des modes et écrit le cache facultatif uniquement en cas de changement. Le fond se charge au premier affichage de la fenêtre principale ; la capacité de réveil par la manette est vérifiée à l’ouverture de Système → Manette et après son activation. Les intervalles de lecture et la restauration des écrans sont conservés. La sélection de la manette utilise des tampons préparés sans allocation à chaque lecture. Les recherches répétées réutilisent les données Steam inchangées et continuent de vérifier les exécutables indisponibles.

## Manettes et connexion à Windows

Pendant une session Steam Big Picture, Console Mode peut activer la souris à la manette pour les raccourcis GOG compatibles et le REDlauncher des éditions Steam de Cyberpunk 2077 et The Witcher 3. Les gestes PS / Guide sur manette physique et le passage du focus au lanceur restent à vérifier.

Le composant facultatif de connexion à Windows est fourni séparément. La connexion par mot de passe et le déverrouillage par code PIN ont été testés dans une machine virtuelle. La connexion des manettes physiques avant l’ouverture de session reste à vérifier. Voir le [guide](docs/GUIDE.fr-FR.md) et les [notes du composant](tools/ConsoleMode.ControllerAccess/README.md).
