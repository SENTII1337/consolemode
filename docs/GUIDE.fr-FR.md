# Guide de Console Mode

Les détails qui ne tiennent pas dans le [README](../README.fr-FR.md).

[English](GUIDE.md) · [Português (Brasil)](GUIDE.pt-BR.md) · [Español](GUIDE.es-ES.md) · [Deutsch](GUIDE.de-DE.md) · Français · [Русский](GUIDE.ru-RU.md) · [Polski](GUIDE.pl-PL.md)

## Accueil et raccourcis de la manette

Sur l’**Accueil**, **Jouer** lance la session avec les vérifications habituelles de l’écran. **…** ouvre les réglages de session. Le test de connexion du téléviseur dans **Système → TV** ne s’exécute qu’à votre demande. Sélectionnez une carte pour modifier le raccourci affiché.

Pour les nouveaux profils, le raccourci du panneau fonctionne uniquement en session. Après une mise à jour, la combinaison est proposée une fois si le menu n’a pas de raccourci. Vos affectations sont conservées. Modifiez ou supprimez les raccourcis dans **Système → Manette**. Les conflits sont signalés. **Select + X / Create + □** ouvre par défaut la vue des tâches.

Après la mise à jour, désactivez **Menu de session hors du mode console** pour limiter le raccourci aux sessions. Si PS ou Xbox Guide est associé à Home, choisissez **Action du bouton Home → Démarrer une session console** pour lancer la session depuis le bureau et laisser la touche disponible pour Steam pendant la partie.

Si Windows n’a détecté aucun écran pendant le verrouillage du PC, ramenez Console Mode au premier plan ou réessayez de lancer la session depuis la zone de notification ou avec la manette. L’application vérifie à nouveau la liste vide et conserve le téléviseur choisi. Vous pouvez aussi actualiser la liste complète dans les paramètres.

### Réglages de la manette, des écrans et du téléviseur

- Les réglages rapides vérifient la disponibilité des modes d’affichage et des sorties audio. Ouvrez chaque option pour afficher la liste à jour. Si vous débranchez le téléviseur ou le casque, vérifiez le périphérique choisi avant de confirmer.
- En cours de session, le menu vérifie RTSS en arrière-plan. Le compteur de FPS fonctionne sans `rtss-cli`. Une copie vérifiée de cet outil est nécessaire pour limiter les FPS.
- Pour utiliser un appui court, affectez uniquement le bouton **PS / Xbox Guide** à l’accueil. Les autres combinaisons nécessitent un appui prolongé. Après avoir changé le raccourci, vous pouvez encore désactiver l’appui court pour rétablir le bouton de la Game Bar.
- Si vous retirez **Jouer ici**, choisissez un écran de jeu avant de démarrer. L’actualisation conserve les rôles des autres écrans. Si le support de Playnite portable est absent, reconnectez-le et actualisez les réglages ou choisissez un autre lanceur.
- Le menu plein écran de Console Mode permet de modifier les raccourcis et la langue. Revenez au bureau avant de changer le rôle des écrans ou de tester le téléviseur.
- Samsung et Android TV conservent des adresses Wake-on-LAN distinctes. Si vous utilisez déjà Android TV, laissez la commande du téléviseur Samsung décochée dans l’assistant pour conserver votre configuration.

## De la bibliothèque au jeu

Choisissez **Accueil**, **Bibliothèque** ou **Favoris uniquement** dans **Système → Application → Page d’accueil**. La configuration initiale et la récupération ont priorité. Le lancement direct, le démarrage dans la zone de notification et les raccourcis conservent leur fonction.

Pour accéder aux jeux depuis la zone de notification, choisissez **Ouvrir le menu Console Mode** dans **Action du bouton Home**, puis utilisez le raccourci Home. Le raccourci **Menu de session** ouvre la superposition. Les boutons d’épaule y permettent de passer des réglages rapides au menu complet.

1. Ouvrez **Bibliothèque** avec une gâchette supérieure. L’application lit les manifestes Steam locaux, présente six jeux par page et conserve jusqu’à 12 jaquettes en mémoire. Actualisez la liste après un déplacement ou une désinstallation. Un jeu peut démarrer sans jaquette.
2. Utilisez **Ajouter un jeu (.exe, .url)** pour ajouter un programme de confiance ou un raccourci Steam ou [Playnite](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html). L’import lit l’identifiant du jeu, ignore l’icône et refuse les commandes supplémentaires. Une fois la demande transmise à Playnite, l’état du jeu reste inconnu.
3. Appuyez sur **X / □** ou **Ctrl+F** pour chercher avec le clavier à l’écran. Dans **Système**, le résultat sélectionné mène au réglage. Marquez les favoris avec l’étoile ou **☰ / Options**. Triez par nom, activité récente ou favoris.
4. Choisissez le jeu avec **A / ✕** et confirmez l’image si nécessaire. Steam peut mettre du temps à confirmer le lancement. Si le lanceur ne répond plus, revenez par le menu de session ou la zone de notification.

### Profils et historique local

La roue dentée de la vignette d’un jeu Steam ou d’un programme local permet de régler la résolution, la fréquence, le HDR, la sortie audio et la limite RTSS selon les possibilités. **Valeur de la session** reprend le réglage de la session pour ce champ. **Réinitialiser** efface le brouillon. Enregistrez pour les prochains lancements. Si le lanceur ouvre un autre processus, seuls les arguments peuvent être disponibles. Lors d’un lancement depuis la bibliothèque, ils remplacent les arguments habituels du programme. Ils sont enregistrés en clair. Évitez les mots de passe et les jetons. [Le jeu Steam doit accepter ces arguments](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

L’enregistrement est désactivé par défaut. Activez-le dans **Bibliothèque → Historique de jeu** et enregistrez. Le PC conserve jusqu’à 100 sessions terminées. Seuls les intervalles confirmés sont comptés. Si la surcouche RTSS fournit des mesures, les moyennes d’utilisation du processeur et du GPU du système apparaissent. La désactivation conserve les entrées précédentes. Supprimez une entrée ou toutes sans toucher à l’historique Steam.

### Réglages rapides et récupération

- **LB / RB**, **L1 / R1** ou **F2** permettent de passer des réglages rapides au menu complet de session et inversement. Les fenêtres sont dans le menu complet. La roue dentée sur la vignette du jeu permet de modifier son profil.
- Dans le test de la manette, appuyez sur un bouton pour identifier la manette active. Vérifiez les conflits de raccourcis. Le niveau de la batterie et le type de connexion peuvent être inconnus. Après une reconnexion, relâchez les boutons avant d’utiliser un raccourci.
- Dans **Système → Options supplémentaires**, **Mode d’alimentation de la session** sélectionne temporairement un mode Windows existant. Cette option expérimentale est désactivée par défaut. Les changements manuels ultérieurs du mode ou de la limite RTSS sont conservés.
- Annulez la préparation avec **B / ○** ou **Échap**. En cas d’urgence, utilisez **Ctrl+Alt+Maj+R**. Si le raccourci est pris, choisissez **Restaurer la configuration** dans la zone de notification. Rebranchez les écrans absents et réessayez. Dans **Système → Raccourci, aide et données**, choisissez **Enregistrer le diagnostic au format texte**. Le rapport local contient jusqu’à 50 lignes du journal et masque les identifiants reconnus et les noms de profils Windows dans les chemins. Relisez-le avant de le partager.

## Ouvrir le menu avant de jouer sur la TV

1. Pour ouvrir l’accueil en plein écran, vous pouvez définir un raccourci distinct dans **Système → Manette** et choisir **Ouvrir le menu Console Mode** comme action du bouton Home.
2. Par défaut, PS / Xbox Guide reste disponible pour Steam pendant la partie. Si vous lui attribuez une action, **Guide button focuses Steam** peut aussi ouvrir Steam. Changez de combinaison si les deux réagissent.
3. Sur Accueil, choisissez **Menu Console Mode** comme lanceur, puis **Jouer**. L’application prépare la TV et y déplace son propre menu en plein écran, sans encore ouvrir de lanceur externe.
4. Choisissez Steam Big Picture, Playnite, Xbox ou une application et appuyez sur **Ouvrir le lanceur sélectionné**. Fermer Big Picture, Playnite ou l’application surveillée ramène au menu Console Mode sur la TV, en gardant la session active.

**Retour au PC** restaure le bureau et la fenêtre Console Mode dans son état précédent. Choisir directement Steam, Playnite ou un autre lanceur avant **Jouer** conserve le démarrage direct d’origine ; le passage par le menu est facultatif.

Si l’action Home affiche le menu et que son raccourci est configuré, fermer la fenêtre principale avec **X** conserve Console Mode dans la zone de notification ; PS / Xbox peut alors la rouvrir. **Quitter** dans le menu de cette icône ferme complètement l’application.

## RDR2 sur la TV et retour au jeu

Une fois l’écran confirmé par Windows, Console Mode adapte automatiquement la résolution et la fréquence dans le fichier `system.xml` existant et valide de RDR2 avant d’ouvrir le lanceur. Cela vaut aussi pour un démarrage ultérieur depuis Big Picture. La qualité graphique, le moteur de rendu et le mode de fenêtre sont préservés. Si le fichier est absent, illisible ou si le jeu est déjà ouvert, la session continue sans cet ajustement.

Maintenez **Create + △** ou **View/Select + Y** pendant **1 seconde** pour ouvrir le petit panneau. Relâchez puis répétez pour le fermer. **○ / B / Échap** remonte d’un niveau puis redonne la main à la fenêtre précédente du jeu si elle existe encore. La session reste active.

Les valeurs initiales sont sauvegardées avant l’écriture. Au retour ou à la récupération, seuls les champs ayant encore les valeurs appliquées sont restaurés. Si le jeu reste ouvert, la restauration attend sa fermeture, même après un redémarrage de l’application. Le profil du jeu peut modifier le mode ensuite.

Le jeu ou Steam peut aussi recevoir les commandes. Si la superposition Steam est détectée au premier plan, le panneau reste fermé. L’exclusivité des entrées, la mise en pause et la visibilité en plein écran exclusif ne sont pas garanties. Essayez le mode sans bordure ou un autre raccourci.

Le fichier autonome et en anglais [Toggle-UAC.bat](../build/Toggle-UAC.bat) reste un outil manuel avec **Disable UAC**, **Enable UAC** et **Exit**. Il demande les droits administrateur et modifie `EnableLUA` dans tout Windows ; le désactiver réduit la protection et nécessite un redémarrage manuel. Les options de l’installateur utilisent leur propre auxiliaire uniquement après une sélection explicite.

## Notifications Windows et options facultatives de l’installateur

**Couper les notifications pendant le jeu** est activé par défaut dans les paramètres Système. Sur les versions compatibles de Windows, le mode silencieux commence après la préparation de l’écran de jeu et la confirmation de son image. Le retour au PC rétablit l’état précédent ; la récupération traite aussi les sessions interrompues. Un autre profil de notifications choisi manuellement pendant la session est conservé. Les alarmes Windows peuvent toujours apparaître.

L’installateur propose deux options distinctes et décochées : masquer les demandes d’accès du pare-feu sur les réseaux privés/publics et désactiver l’UAC dans tout Windows. Seules les options explicitement choisies demandent une autorisation administrateur commune. Elles ne sont pas mémorisées lors d’une réinstallation et sont toujours ignorées pendant les mises à jour silencieuses. Masquer les demandes conserve le pare-feu et ses règles, sans autoriser l’accès réseau. Désactiver l’UAC réduit la protection et nécessite un redémarrage manuel. L’installateur ne force jamais un redémarrage ; désinstaller Console Mode conserve ces paramètres Windows.

## Modes et restauration

Le tableau décrit les démarrages directs des lanceurs. Avec **Menu Console Mode**, fermer un lanceur ramène au menu natif sur la TV ; **Retour au PC** restaure le bureau.

| Mode | À la sortie |
|------|---------|
| **Steam Big Picture** | Restauration automatique (l'application reste dans la zone de notification) |
| **Playnite en plein écran** | Restauration automatique (l'application reste dans la zone de notification) |
| **Mode Xbox** | Manuelle : utilisez *Restaurer maintenant*, le menu de la zone de notification, ou rouvrez la fenêtre |
| **Application personnalisée** | Restauration automatique quand l'application (ou le processus choisi à surveiller) se ferme |

Si plusieurs processus sont possibles, indiquez le nom de l’exécutable du jeu comme processus à surveiller. Console Mode ne déplace qu’une fenêtre identifiée et limite la recherche automatique du programme démarré par le lanceur. Vous pouvez revenir à tout moment par le menu de session ou la zone de notification.

Après une interruption, Console Mode tente de rétablir les écrans, le son, les réglages de RTSS, les icônes et le pointeur à la prochaine ouverture, y compris à la connexion à Windows. Si les écrans du bureau ne sont pas confirmés, l’application évite de mettre le téléviseur en veille ou de changer de source. La sauvegarde reste disponible après deux tentatives automatiques. Rebranchez les périphériques et choisissez **Restaurer la configuration** dans la zone de notification pour réessayer.

Si le changement de matériel est définitif, lancez une session depuis la fenêtre principale et choisissez **Utiliser le bureau actuel**. L’application archive les anciens fichiers dans le sous-dossier `recovery-…` du dossier de données et demande de confirmer le nouvel écran de jeu. Le démarrage automatique ne fait pas ce choix.

Vous pouvez aussi restaurer à tout moment depuis la zone de notification (*Restaurer la configuration* / *Afficher la fenêtre*). Avec les écrans noirs, **Échap** retire les rideaux.

Avec les écrans noirs, l’application vérifie la disposition des écrans après le réglage de la résolution et du HDR. Si une fenêtre noire risque de couvrir l’écran de jeu ou si Windows ne peut pas la créer, Console Mode annule le démarrage et tente de restaurer le bureau.

Dans le menu complet, **Retour au PC** restaure le bureau. **Quitter Console Mode** ferme aussi l’application. **Y / △** ou **F1** lance la visite.

Si le téléviseur se déconnecte **pendant la session**, ouvrez le menu sur l’écran disponible pour revenir au PC. Pour modifier la résolution ou le HDR, rebranchez l’écran de jeu et rouvrez le menu.

Hors session, activez le raccourci dans **Système → Manette** ou utilisez la zone de notification ou `consolemode://menu`. L’aperçu utilise l’écran de jeu actif ou l’écran principal. Les réglages de l’écran et du son persistent. Les options de FPS nécessitent une session.

Au retour au menu intégré de Console Mode, l’application vérifie la position actuelle de l’écran de jeu. Si le téléviseur est indisponible, le menu de session s’ouvre sur l’écran principal pour permettre le retour au bureau. Rebranchez le téléviseur et rouvrez le menu pour régler la résolution et le HDR.

Le **raccourci de l'affichage des tâches** fait à la manette ce que fait Win + Tab : il ouvre l'affichage des tâches de Windows avec toutes les fenêtres ouvertes, en session ou non. Tant qu'il est ouvert, la croix ou le stick gauche choisit la fenêtre (maintenir répète), **A** l'ouvre et **B** ferme l'affichage ; le raccourci le ferme aussi. Il est activé d'origine sur **Select + X** ; changez-le ou désactivez-le dans **Système → Manette → Raccourci manette pour l'affichage des tâches** (le bouton Xbox seul marche aussi, maintenu, s'il n'est pas le raccourci pour ouvrir Console Mode). Les trois premières fois, un avis montre les boutons avant l'ouverture de l'affichage, car rien n'apparaît par-dessus. Avec une manette Xbox, c'est Windows qui déplace la sélection ; avec une manette PlayStation, que Windows ne comprend pas à cet endroit, c'est Console Mode (désactivez **Naviguer dans l'affichage des tâches avec une manette PlayStation** si vous utilisez DS4Windows ou Steam Input et que les commandes se répètent).

## L'interface

Console Mode a une seule interface, conçue comme celle d'une console : elle occupe tout l'écran et marche avec une manette Xbox ou PlayStation, la souris ou le clavier (cliquez sur un onglet ou utilisez Page précédente / Page suivante ; Entrée et Échap font office de A et B). À la première ouverture, une visite guidée passe par les onglets, les lanceurs, le bouton Jouer, les écrans, les réglages rapides et les raccourcis manette ; chaque étape avance seule une fois le temps de la lire écoulé (la barre sous la carte montre ce qu'il reste), **A** avance tout de suite, **B** la passe. Pour la revoir : **Système → Application → Tutoriel**. Pendant le chargement, l'application affiche une ouverture avec son logo et un son d'entrée ; n'importe quel bouton la passe, de temps en temps, par surprise, c'est une inspirée de la Xbox 360 ou de la PS4, avec le son de la console ; **Système → Application** choisit un style (ce qui met fin aux surprises), la montre tout de suite et désactive l'ouverture ou seulement son son.

Dans **Système → Manette**, choisissez la disposition des boutons : **Automatique**, **Xbox** ou **PlayStation**. L'aperçu et les libellés des raccourcis suivent ce choix, qui est enregistré à la fermeture de l'application. Seuls les symboles affichés changent ; les entrées de la manette gardent leur correspondance actuelle.

L'onglet **Système** réunit tous les réglages, y compris les raccourcis manette, Playnite, contrôle de la TV, les FPS personnalisés, la disposition du compteur d'IPS, les arguments de l'application personnalisée, le rapport de diagnostic et le dossier de données. Les valeurs sont conservées après un redémarrage de l'application.

Ouvrez l'action de raccourci à configurer, choisissez **Définir** ou **Modifier**, maintenez la combinaison voulue sur une manette, puis relâchez les boutons. **Supprimer** désactive ce raccourci. Pendant la capture, les boutons de la manette ne naviguent pas dans l'interface ; utilisez **Annuler** ou **Échap** pour arrêter la capture. Hors capture, **B** quitte l'éditeur. Les champs d'adresse et de FPS personnalisés acceptent la saisie au clavier.

Au retour de Big Picture, **Réduire Steam dans la zone de notification au retour au PC** ferme la fenêtre du client tout en laissant Steam en marche. Si l'option est désactivée, le client de bureau reste ouvert. Les fenêtres de Steam ne sont pas touchées quand un jeu est en cours ou quand son état ne peut pas être vérifié.

Changer d'écran principal peut amener Windows à mélanger les icônes du bureau. **Remettre les icônes du bureau à leur place** (activé par défaut) enregistre leur position avant la session et les remet en place une fois le bureau restauré. Sans effet si **Réorganiser automatiquement les icônes** est activé sur le bureau, car Windows les place alors lui-même. **Masquer les icônes du bureau pendant la session** (désactivé par défaut) les masque pendant la session, pour un rendu net de console, et les réaffiche au retour sur le PC ; des icônes déjà masquées le restent, et une session interrompue les réaffiche à la prochaine ouverture.

**Écarter le pointeur de la souris** (activé par défaut) : quand le lanceur apparaît sur la TV, le pointeur part dans le coin inférieur droit de l'écran de jeu, puis encore quelques secondes plus tard, car Steam le recentre à l'ouverture de Big Picture. Au retour sur le PC, il revient là où il était. Masquer complètement le pointeur reste un choix du menu de session.

**Réveiller le PC avec la manette** recherche les périphériques proposés par Windows à l’ouverture des réglages de la manette. Choisissez un périphérique et acceptez la demande de Windows. L’application relit son état. Testez la sortie de veille et consultez `powercfg /lastwake`. Un résultat vide ne permet pas de conclure. Cette fonction est indépendante du Wake-on-LAN du téléviseur, de la veille prolongée et de la mise sous tension du PC.

Les **profils par jeu** donnent à chaque jeu Steam sa propre résolution, son HDR, sa limite de FPS et sa sortie audio. Pendant que le jeu tourne, ouvrez le menu de la session et choisissez **Profil du jeu → Enregistrer les réglages actuels pour…** : ce qu'utilise l'écran de jeu à ce moment-là est enregistré. La prochaine fois que ce jeu démarre pendant une session, Console Mode applique le profil et, quand le jeu se ferme, l'écran revient à son état précédent. Le jeu est détecté via Steam, qu'il soit lancé depuis Big Picture, Playnite ou l'application Xbox. Les profils enregistrés sont listés dans Système → À l'entrée en mode console → **Profils par jeu**, où vous pouvez les supprimer.

Pour un jeu hors Steam, ajoutez son `.exe` ou son lanceur comme **Application personnalisée**. Par exemple, ajoutez Epic Games Launcher puis saisissez le nom de l’exécutable du jeu, comme `Jeu.exe`, dans **Processus à surveiller**. Ouvrez cette tuile, lancez le jeu et enregistrez son profil dans le menu de session. Windows doit pouvoir identifier un seul processus et y accéder. Le profil suit le chemin complet de l’exécutable. Les jeux qui partagent cet exécutable ont le même profil. Si vous déplacez le jeu, enregistrez à nouveau son profil. Un jeu Steam détecté a priorité. Fermer le jeu ramène au menu natif ou au PC, même si le lanceur reste ouvert.

Le profil restaure seulement les réglages qu’il contient et dont la valeur initiale était disponible. Par exemple, avec un profil limité aux FPS, un changement manuel de sortie audio est conservé à la fermeture du jeu. Si le jeu a défini la première limite RTSS de la session, les réglages globaux précédents du limiteur sont rétablis à sa fermeture.

## API de contrôle local

Après la configuration initiale, `consolemode://menu` ouvre l’aperçu sur le bureau même si l’application est fermée. La configuration et les avertissements de récupération sont prioritaires. Le menu de session est aussi accessible dans la zone de notification. Si le démarrage et l’arrêt sont demandés pendant le chargement, l’arrêt est prioritaire.

Les liens `consolemode://` s'envoient sans attendre de réponse. Les outils qui ont besoin d'une réponse (un agent de contrôle à distance qui tourne comme service Windows, un plugin Stream Deck qui indique si le mode console est actif) peuvent utiliser le canal nommé `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` tant que l'application tourne : envoyez une ligne JSON, recevez-en une en retour.

```
→ {"cmd":"status"}          // or "start", "stop", "show"
← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
```

Envoyez en cinq secondes une ligne UTF-8 de 4096 octets maximum avec un seul champ `cmd`. Le canal accepte huit clients locaux simultanés au maximum, réservés à l’utilisateur connecté et à LocalSystem. `status` consulte uniquement l’état. `start`, `stop` et `show` exécutent les actions habituelles de l’application. En cas d’échec, la réponse contient `ok:false` et `error`. Si `restorePending:true` apparaît, vérifiez l’application avant une nouvelle session.

## Configuration initiale et polonais

À la première ouverture interactive, un assistant propose trois étapes : TV, écran de jeu et mode vidéo, puis lanceur avec test de la TV. Le bureau Windows ne change qu’au démarrage d’une session. Pour relancer l’assistant : **Système → Application → Configuration initiale**.

L’application et l’installateur proposent **Polski**. Un Windows polonais ou ce choix dans l’installateur le sélectionne automatiquement ; vous pouvez aussi le choisir dans **Système → Application → Langue**. Sept langues sont disponibles.

## Contrôle de la TV

Système → **TV** peut réveiller une TV compatible et choisir l’entrée HDMI du PC. **Ne pas la contrôler** n’envoie rien. Avant de réveiller la TV au début de la session, Console Mode enregistre la disposition des écrans et les sorties audio par défaut pour pouvoir annuler les modifications effectuées par Windows à la connexion HDMI. Si la préparation de la TV Samsung échoue, le démarrage est annulé et la restauration commence. Par défaut, la TV Samsung reste allumée. Les erreurs de commande d’Android TV ne bloquent pas le démarrage. Android TV peut aussi exécuter une commande et se mettre en veille une fois le bureau restauré.

La plupart des cartes graphiques de PC ne transmettent pas de HDMI-CEC ; ces intégrations utilisent donc le réseau local. L’image et le son passent toujours par le câble HDMI du PC.

### Samsung Tizen (réseau)

L’intégration vise les TV Samsung Tizen proposant l’interface locale IP Remote. Recherche, appairage, allumage et commandes HDMI ont été vérifiés avec une **Q77D** ; la compatibilité avec tous les modèles ou micrologiciels Tizen n’est pas garantie.

1. Allumez la TV et connectez-la au même réseau local que le PC. Activez **Allumer avec un appareil mobile** et **IP Remote** dans **Paramètres → Tous les paramètres → Connexion → Réseau → Paramètres experts** (les noms peuvent varier).
2. Sélectionnez **Samsung Tizen (réseau)** et **Rechercher les TV Samsung**. Une seule TV est sélectionnée automatiquement ; sinon, choisissez la vôtre. L’application enregistre l’IP et le MAC de la connexion active. Ethernet et Wi-Fi ont des MAC différents. Vous pouvez aussi saisir les adresses manuellement. Une TV en veille peut ne pas répondre ; sans résultat, les données enregistrées sont conservées. Démarrer ou tester sans MAC lance aussi la recherche.
3. Choisissez la Samsung connectée comme **écran de jeu**. Pour une connexion directe à **HDMI 1–4**, l’application lit le port dans les données EDID de l’écran. Récepteurs, adaptateurs, données manquantes ou autre écran sélectionné peuvent empêcher la détection ; l’application ne devine pas l’entrée.
4. Lancez le **test de la TV** et acceptez l’autorisation sur son écran. L’appairage est enregistré localement, chiffré pour l’utilisateur Windows connecté sur ce PC. Copier les données vers un autre utilisateur ou PC peut imposer un nouvel appairage.

Au démarrage suivant, l’application envoie Wake-on-LAN, utilise l’appairage enregistré pour demander explicitement **l’allumage**, attend la confirmation de l’état allumé, puis choisit et confirme l’entrée HDMI détectée. Une valeur HDMI mémorisée ne prouve pas le réveil. Le lanceur ne démarre que si Windows confirme aussi un mode vidéo actif, une surface de bureau et l’écran de jeu comme écran principal. En cas d’échec, le démarrage s’arrête ou le bureau est restauré si les écrans ont déjà été modifiés.

Si le téléviseur en veille disparaît de Windows, l’écran et le mode enregistrés restent sélectionnés. Quand le contrôle du téléviseur est activé, l’application attend le retour du même écran au réveil. Sinon, rebranchez-le et actualisez les paramètres et les appareils ou choisissez un autre écran. Windows doit aussi valider les modes marqués comme enregistrés.

Choisissez 3840 × 2160 à 120 Hz uniquement si Windows et la TV proposent ce mode. Avec les données précises du pilote, 59,94 et 60 Hz sont distincts. Un ancien réglage de 120 Hz en nombre entier peut accepter une lecture à 119 Hz. Si la fréquence reste à 60 Hz, le test échoue. Confirmez l’image sous 15 secondes ou l’application tentera d’annuler la modification. Rebranchez l’écran d’origine si la récupération est en attente.

Pour **réveiller uniquement**, laissez l’adresse Samsung vide et conservez le MAC : seul Wake-on-LAN est envoyé ; le test confirme l’envoi, pas la réponse de la TV. Ce mode ne choisit pas HDMI et ne met pas la TV en veille. La TV doit rester alimentée. Les modèles sans les commandes IP Remote requises peuvent utiliser ce mode s’ils prennent en charge Wake-on-LAN.

Si DHCP change l’adresse de la TV, l’application peut rechercher et retrouver la même TV grâce à son identité enregistrée ou son MAC actif. L’appairage est conservé après un changement d’IP ; aucune autre TV n’est choisie silencieusement. Cette récupération doit encore être vérifiée pour chaque réseau et modèle. Saisissez l’adresse IPv4 privée du téléviseur avec quatre nombres séparés par des points. Si plusieurs appareils correspondent, sélectionnez à nouveau le téléviseur dans les réglages avant de réessayer.

Pour chaque TV reconnue, choisissez de 1 à 5 envois Wake-on-LAN dans **Tentatives de réveil réseau**. **Délai par étape pour la TV et le HDMI** propose un délai automatique ou de 5 à 60 secondes pour chaque vérification de l’alimentation et de l’entrée. Si les données EDID manquent, sélectionnez HDMI 1–4 dans **Entrée du PC sur ce téléviseur**. Testez la TV et consultez la dernière étape signalée. L’envoi du paquet seul ne confirme pas l’image.

**Veille après réveil confirmé** est une option expérimentale désactivée par défaut. La TV doit se déclarer éteinte, accepter la commande d’allumage de cette session, se déclarer allumée et confirmer l’entrée HDMI. Après le retour du bureau sur un autre écran, l’application vérifie à nouveau l’identité, le certificat et l’entrée. Un test, un simple envoi Wake-on-LAN, une TV déjà allumée, une autre source ou une récupération après interruption laissent la TV allumée. Vérifiez la compatibilité avec le micrologiciel de votre Q77D.

### Google TV / Android TV

TCL, Sony, Hisense, Philips et les autres TV sous Google TV ou Android TV, via ADB (le protocole de débogage d'Android). Rien à installer sur le PC.

1. Sur la TV : **Paramètres → Système → À propos** (Settings → System → About), appuyez 7 fois sur **Build de l'OS Android TV** (Android TV OS build) pour débloquer les options pour les développeurs.
2. **Paramètres → Système → Options pour les développeurs** (Developer options) : activez le **Débogage USB** (USB debugging) (sur certaines TV, **Débogage réseau** / **ADB via le réseau**).
3. Dans Console Mode, choisissez *Google TV / Android TV (réseau)*, saisissez l'adresse IP de la TV (Paramètres → Réseau sur la TV ; réservez-la dans votre box ou routeur) et l'entrée HDMI utilisée par le PC.
4. Appuyez sur **Tester maintenant**. La TV demande « Autoriser le débogage depuis cet ordinateur ? » (Allow debugging from this computer?) : cochez **Toujours autoriser** (Always allow) et appuyez sur **Autoriser** (Allow).

La clé ADB du PC est stockée chiffrée pour votre utilisateur Windows (DPAPI), donc la TV ne pose la question qu'une fois. Si le dossier de données est copié vers un autre utilisateur Windows ou un autre PC, la clé n'y est pas lisible : l'application en crée une nouvelle et la TV redemande « Autoriser le débogage ? ».

Le réveil utilise la touche de réveil d'Android, puis la touche **HDMI 1-4**. Si votre TV ignore cette touche, renseignez dans **Commande d'entrée (avancé)** n'importe quelle commande shell Android qui ouvre l'entrée du PC. Si la TV disparaît du réseau en veille, indiquez son **Adresse MAC** pour que l'application envoie d'abord un Wake-on-LAN (l'option « Réveil par le réseau » / « Réveil par Wi-Fi » de la TV doit être activée).

Quand le bureau revient, la **Commande au retour sur le PC** (facultative) est envoyée d'abord à la TV, par exemple `input keyevent 3` pour son écran d'accueil ou la commande d'une autre entrée ; ensuite la veille, si elle est activée.

Le « Débogage sans fil » (Wireless debugging) avec code d'association (téléphones Android 11+) est un autre protocole, encapsulé en TLS, et n'est pas pris en charge : utilisez le débogage USB / réseau.

## Extras facultatifs

Activez **Système → Options supplémentaires → Économie de ressources** pour libérer les jaquettes de l’accueil, le fond personnalisé et les icônes des tuiles lorsque la fenêtre principale passe en arrière-plan pendant la session. Ces images se rechargent au retour. Après la première seconde, le compteur actualise les données matérielles toutes les 3 s. La batterie est vérifiée chaque minute en jeu et toutes les 30 s quand un menu est au premier plan. Les FPS, le temps par image et les raccourcis conservent leur rythme habituel. Cette option est désactivée par défaut.

### HDR

Avant de modifier le HDR en session, Console Mode enregistre l’état initial et le chemin du périphérique dans `hdr_backup.json`. Si l’écran manque après un arrêt inattendu, rebranchez-le et choisissez **Restaurer la configuration** dans la zone de notification. Pour des écrans dupliqués partageant la même source, utilisez le mode étendu pour identifier la cible.

Active le HDR sur l'écran de jeu tant que le mode console est actif. Il est désactivé (ou remis dans son état précédent) à la sortie.

### VRR

Avant d’activer le VRR de Windows, Console Mode enregistre l’état précédent dans `vrr_backup.json`. À la fermeture ou au prochain démarrage, il rétablit ce réglage et préserve les autres modifications de DirectX. Si le VRR était déjà actif, il le laisse tel quel.

Console Mode peut activer ou désactiver le paramètre Windows de fréquence d'actualisation variable (VRR). Pour de meilleurs résultats, activez aussi VRR / G-SYNC / FreeSync dans le **panneau de configuration du GPU** (NVIDIA ou AMD).

### Limite de FPS (RTSS)

Dans **Système → Options supplémentaires**, détectez RTSS ou confirmez son installation avec WinGet. En cas d’échec, vous pouvez ouvrir Guru3D. Après l’installation manuelle, choisissez **Vérifier à nouveau** ou indiquez le fichier signé `RTSS.exe`. Sans `rtss-cli`, le compteur fonctionne mais la limite de FPS est désactivée.

Avant de démarrer, choisissez **Session → Limite de FPS → Personnalisé**, saisissez un entier positif et sélectionnez **Enregistrer**. Annuler conserve la valeur précédente. Dans le profil du jeu, **Valeur de la session** reprend la limite de la session. **Aucune limite** désactive le limiteur de RTSS pendant le jeu.

Si WinGet prend plus de cinq minutes, les paramètres redeviennent disponibles. Terminez ou annulez l’installation, puis choisissez **Vérifier à nouveau**. Tant que WinGet est en cours d’exécution, la vérification ne lance pas de deuxième installation et ne propose pas de nouveau téléchargement.

Console Mode vérifie `rtss-cli` avant de l’exécuter. Redémarrez l’application pour réparer une copie endommagée avec le fichier fourni. La copie précédente reste dans le dossier `tools` avec la mention `.bak-` dans son nom.

Après deux échecs consécutifs d’écriture dans la surimpression RTSS, Console Mode suspend les relevés du processeur et de la carte graphique. L’application vérifie si un emplacement est disponible à des intervalles de dix secondes maximum. Les relevés reprennent automatiquement dès que l’écriture réussit.

Si la limite n’est pas rétablie, vérifiez RTSS et choisissez **Restaurer la configuration** dans la zone de notification. Console Mode conserve `backup_rtss_fps.json` jusqu’à confirmation de la limite et de l’état du limiteur. Il réessaie au prochain démarrage.

Plafonne la fréquence d'images globale pendant le mode console (utile sur une TV 60 Hz). Nécessite RTSS installé et lancé. La limite précédente est rétablie à la sortie.

## Limitations

- Les configurations multi-écrans varient ; sur certaines, la restauration peut demander un second essai depuis la zone de notification
- Le mode Xbox ne détecte pas la fin du plein écran : restaurez manuellement
- La limite de FPS est globale (limitation de RTSS), pas par écran
- La version WinUI 3 nécessite actuellement Windows pour être compilée (`net8.0-windows`)

## Dépannage

### Impossible de lire les paramètres

Si `config.json` est endommagé, l’application essaie de charger la copie précédente dans `config.json.bak`. Vérifiez et confirmez à nouveau l’écran de jeu. Le prochain enregistrement conserve le fichier endommagé sous le nom `config.json.invalid-…`. Si les deux copies sont inutilisables, vérifiez les réglages par défaut avant d’enregistrer. Si le fichier est verrouillé, fermez l’autre éditeur et rechargez les paramètres. Avec des paramètres récupérés, le démarrage automatique ouvre la fenêtre principale pour vérification. Vérifiez l’écran et le lanceur, puis démarrez manuellement ou rechargez le fichier corrigé.

Si un autre programme modifie ou supprime `config.json`, Console Mode annule la prochaine sauvegarde et préserve les modifications. Hors session, choisissez **Système → Écran de jeu → Actualiser les paramètres et les appareils** pour relire le fichier et détecter les écrans, sorties audio et lanceurs. La taille du fichier est limitée à 8 Mio.

### La disposition du bureau n'a pas été restaurée

Ouvrez le menu de la zone de notification et choisissez **Restaurer la configuration**. Si la disposition semble encore incorrecte, choisissez à nouveau **Restaurer la configuration** une fois que Windows a fini d'appliquer le changement d'écrans. Vous pouvez aussi rouvrir la fenêtre depuis la zone de notification et restaurer manuellement.

### Le son est resté sur la sortie précédente

Vérifiez que la sortie souhaitée est disponible dans Windows. Console Mode conserve la sélection HDMI quand le téléviseur est éteint et réessaie pendant la session. Le mode automatique privilégie les sorties qui viennent de s’activer. Après dix secondes, il peut aussi choisir une sortie déjà active portant le nom de l’écran de jeu.

Avant de réveiller le téléviseur, Console Mode enregistre séparément les sorties par défaut de Windows pour la console, le multimédia et les appels. Si un ancien appareil est débranché, reconnectez-le et relancez la restauration depuis la zone de notification.

La sélection automatique de la sortie audio du téléviseur ignore les haut-parleurs de manette identifiés par leur nom. Pour écouter le son via la manette, choisissez sa sortie audio manuellement.

### La manette est détectée mais ne fait rien (DualSense / DualShock)

Dans **Tester la manette**, appuyez sur Create puis sur △ avec la même manette. Comparez HID natif et XInput. **0x0020** correspond à Create/Select et **0x8020** aux deux boutons ensemble. Si une source affiche seulement **0x8000**, essayez une autre combinaison. Lancez l’application avec `CONSOLEMODE_CONTROLLER_TRACE=1` pour journaliser les changements pendant l’affectation et le jeu. Les raccourcis globaux sont suspendus durant le test.

### Le HDR ou le VRR n'a pas changé

Vérifiez que l'écran de jeu prend en charge la fonction et que le HDR est activé dans Windows. Pour le VRR, activez aussi G-SYNC ou FreeSync dans le panneau de configuration du GPU si besoin.

## Compiler depuis les sources (Windows)

Voir la section du guide en anglais : [GUIDE.md#build-from-source-windows](GUIDE.md#build-from-source-windows).

Sous Windows, `build/Publish-ConsoleMode.ps1 -Target All` produit `dist/ConsoleMode-Portable-x64.exe` et `dist/ConsoleMode-Setup-x64.exe` avec leurs composants. L’utilisateur n’a pas à installer séparément les runtimes .NET ou Windows App SDK. Le portable extrait ses composants localement au premier lancement et conserve les réglages à côté de l’EXE ; l’installateur utilise `%LOCALAPPDATA%\ConsoleMode`. La compilation nécessite le SDK .NET et Inno Setup ; `-DotnetPath` et `-InnoSetupCompiler` permettent de désigner des outils locaux. Cela produit des fichiers locaux, pas une version publiée. La mise à jour consulte le fork [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases).

La compilation locale produit aussi `dist/ConsoleMode-Portable-x64.zip`. L’option `-Target PortableZip` crée uniquement le ZIP sans Inno Setup. Extrayez toute l’archive et lancez `ConsoleMode.exe` dans le dossier de la version. Pour les mises à jour, l’application ouvre la page des versions de ce fork. Terminez la session, quittez l’application, extrayez la nouvelle version dans un autre dossier et copiez-y `ConsoleMode_Data` avant le premier démarrage. Gardez l’ancien dossier jusqu’à la vérification des paramètres.

Les versions stables ne proposent les bêtas et les versions candidates que si vous activez les versions de test. Le programme vérifie la mention de préversion sur GitHub et le suffixe du numéro de version. Les anciennes installations portant le suffixe Samsung peuvent passer à une version stable plus récente.

*Cette page est une traduction du guide en anglais. En cas de différence, c'est la version anglaise qui fait foi.*

## Démarrage et tâches en arrière-plan

Si Console Mode démarre dans la zone de notification, l’écran d’accueil se charge à la première ouverture de la fenêtre principale. Le menu de session reste accessible sans charger l’accueil.

La lecture de la manette réutilise ses tampons. Le rafraîchissement des écrans partage la lecture des modes et écrit le cache facultatif uniquement en cas de changement. Le fond se charge au premier affichage de la fenêtre principale ; la capacité de réveil par la manette est vérifiée à l’ouverture de Système → Manette et après son activation. Les intervalles de lecture et la restauration des écrans sont conservés. La sélection de la manette utilise des tampons préparés sans allocation à chaque lecture. Les recherches répétées réutilisent les données Steam inchangées et continuent de vérifier les exécutables indisponibles.

## Manettes, lanceurs et sessions Windows dans la compilation du code

Dans Système, importez un raccourci de jeu existant (.lnk). Le fichier EXE, les arguments et le dossier de travail sont enregistrés. Un raccourci Galaxy conserve sa commande d’origine. Vérifiez le nuage et les mods pour chaque jeu. Aucun argument de contournement du lanceur n’est ajouté automatiquement.

Le contrôle de la souris à la manette agit uniquement dans le lanceur choisi, REDlauncher du dossier du jeu ou l’installation CDPR standard de l’utilisateur. L’entrée est suspendue lorsque le jeu ou une autre fenêtre prend le focus. Le contrôle manuel reste disponible dans le menu de session.

Pendant une session console Steam Big Picture, la souris automatique prend aussi en charge les éditions Steam installées de Cyberpunk 2077 et The Witcher 3 et les raccourcis GOG/Galaxy compatibles ajoutés à Steam. L’option se trouve dans Système → Manette. Seuls le compte Steam actif et le jeu en cours sont lus. Désactivez-la si Steam Input contrôle déjà la souris.

Une seule manette Xbox ou PlayStation commande le pointeur. Relâchez les touches et les sticks après l’ouverture du menu ou la reconnexion. PS / Guide reste associé à Steam pendant ses sessions. Console Mode utilise son propre raccourci de session configurable.

Le canal local de la compilation du code porte le nom `ConsoleMode.Control.<SID>.<SessionId>`. Utilisez le SID Windows de l’utilisateur voulu et l’identifiant de session de l’application. Les services doivent cibler cette session explicitement. Les commandes de modification renvoient `session_inactive` si la session est verrouillée ou déconnectée. Les données portables du code sont dans `ConsoleMode_Data/users/<SID>`. Les originaux sont préservés et la migration importe uniquement les fichiers appartenant à l’utilisateur Windows actuel.

Le [composant facultatif de connexion à la manette](../tools/ConsoleMode.ControllerAccess/README.md) a réussi les tests de mot de passe et de déverrouillage par PIN dans une VM Windows isolée. Le stick et la croix maintenue déplacent le pointeur, A / ✕ clique, Menu / Options ouvre le clavier Windows et B / ○ revient. L’application principale ne l’installe pas. L’USB/Bluetooth natif avant connexion et les autres matériels nécessitent les [tests manuels](TESTING.md).

Si le dossier portable ne permet pas de protéger l’accès, la compilation du code utilise un dossier par copie dans `%LOCALAPPDATA%/ConsoleModePortable`. L’application affiche le dossier de données réel. Les originaux partagés sont conservés.


**Gestes du bouton PS / Guide.** Un appui ouvre Steam Big Picture sur le bureau ou conserve la superposition Steam en jeu. Deux appuis affichent Console Mode. Maintenez 5 secondes pour sa superposition. Les combinaisons conservent leurs actions.
