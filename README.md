# ElgatoLink V1.00

**FR** · [English below](#english)

Application Windows **légère** pour piloter un **Stream Deck XL** (8 × 4 touches) sans l'application d'Elgato : environ **50 Mo** de mémoire et presque 0 % de processeur, contre environ 1 Go pour l'application d'origine. Un seul fichier `.exe`, aucune installation, aucune dépendance (Windows 10/11 avec .NET Framework 4.8, déjà présent).

> Projet indépendant, sans lien avec Elgato / Corsair. « Stream Deck » est une marque d'Elgato. Testé sur un Stream Deck XL (USB `0FD9:008F`). Les autres modèles ne sont pas pris en charge.

## Fonctions

- **Touches** : ouvrir une application (la ramène au premier plan si elle tourne déjà), ouvrir un fichier ou dossier, site web, raccourci clavier (plusieurs possibles), saisie de texte (émojis compris), touches multimédia (précédent, lecture/pause, suivant, arrêt, muet, volume), luminosité, veille, **multi-action** (suite de raccourcis, applications, textes et délais).
- **Pages et dossiers** : pages suivante/précédente, dossiers, retour au dossier parent.
- **Éditeur** (icône près de l'horloge, clic droit, « Ouvrir l'éditeur ») : grille 8 × 4, liste d'actions à droite (double-clic ou glisser-déposer), propriétés en dessous, titre, couleur, image personnalisée, copier/coller/effacer, déplacer une touche par glisser-déposer.
- **Import d'un profil Stream Deck d'Elgato** (pages, dossiers, images, titres, raccourcis, multi-actions) : fait automatiquement au premier lancement, ou à la demande (« Importer Elgato… »).
- **Touche Météo Alertes** (reprise de [StreamDeckMeteo](https://github.com/F5pbgLudovic/StreamDeckMeteo)) : température, rafales, pression, alertes **vent** et **orage** (écran d'alerte plein format, contour jaune clignotant, un appui arrête l'alerte 1 h), 6 écrans de détail par appuis courts, boucle automatique par appui long. 28 sources de prévisions au choix. Données [Open-Meteo](https://open-meteo.com) (CC BY 4.0).
- **La touche…** : modèle, numéro de série et **version du micrologiciel**. La mise à jour du micrologiciel n'est volontairement **pas** faite par ElgatoLink (protocole non public, risque de rendre la touche inutilisable) : le bouton ouvre l'application Elgato pour cela.
- **Icônes** : dessins vectoriels haute définition (rendu 4×, JPEG qualité 100), vraies icônes des applications, favicon des sites web, logos de marque (Twitch, YouTube, Kick, Facebook).
- **Vérification du micrologiciel** : au démarrage puis toutes les 24 h, une bulle prévient quand une application Elgato plus récente (donc un micrologiciel possible) existe.
- Démarrage avec Windows (case dans l'éditeur).

![éditeur](docs/demo-editeur.png)

Page d'exemple (OBS : REC en cours en rouge, direct Twitch en rouge vif) et page « Bureau » (page fictive) :

![page OBS](docs/demo-page1.png)
![page Bureau](docs/demo-page2.png)

Touche Météo :

![écrans](docs/ecrans-principaux.png)
![alerte](docs/ecrans-alerte.png)

## OBS Studio

Touches OBS (scène, REC, pause, direct, caméra virtuelle, replay, muet d'une source, source visible, transition, raccourci) via le serveur WebSocket d'OBS (Outils > Réglages du serveur WebSocket), réglé dans « Réglages OBS… » (le mot de passe est chiffré par Windows, DPAPI, pour votre session). Éditeur : Suppr, Ctrl+Z / Ctrl+Y, Ctrl+C / Ctrl+V.

- **Direct** : fond noir au repos, **rouge vif** pendant le direct. **REC** : bouton gris sur fond noir, **rouge clignotant** pendant l'enregistrement, orange en pause.
- **Cibles multi-sorties** (Twitch = flux principal d'OBS ; YouTube, Kick, Facebook… via le plugin [OBSLink](https://github.com/F5pbgLudovic/OBSLink) ≥ 1.13) : appui court = démarrer/arrêter, appui long (> 0,8 s) = arrêter. L'état réel est lu dans `%APPDATA%\obs-studio\plugin_config\OBSLink\status.json` ; avec un plugin plus ancien, ElgatoLink retient ce qu'il a demandé.

## Commande réseau

Action « Commande réseau » : requête HTTP (GET, ou POST avec contenu), message UDP ou TCP vers un hôte:port, avec fin de ligne en option.

## Configuration d'exemple

Le dossier [exemples/](exemples/) contient une configuration complète prête à l'emploi (8 pages : navigateurs, applications, raccourcis, émojis, liens, page OBS de 30 touches, météo) avec ses images. Pour l'installer (ou restaurer une sauvegarde) : fermez ElgatoLink, puis lancez `exemples\installer-exemple.ps1` (votre `config.json` actuel est gardé en `config.json.avant-exemple`). Ensuite : « Réglages OBS… » pour votre mot de passe, la touche Météo pour votre position, et modifiez les chemins des applications qui ne sont pas chez vous.

## Utilisation

1. **Fermez l'application Stream Deck d'Elgato** (une seule application peut piloter la touche à la fois).
2. Lancez `ElgatoLink.exe`. Au premier lancement, le profil Elgato (« F5PBG » s'il existe, sinon le plus récent) est importé.
3. Icône près de l'horloge : clic gauche (ou double-clic) = éditeur, clic droit = menu (éditeur, quitter).

Configuration et images : `%APPDATA%\ElgatoLink\` (`config.json`, `images\`, `elgatolink.log`).

## Compilation

```powershell
.\build.ps1        # compilateur C# livré avec Windows (csc 4.x) -> dist\ElgatoLink.exe
```

Aperçus sans la touche (PNG) : `ElgatoLink.exe --apercu dossier` (pages et écrans météo), `--apercu-editeur dossier` (éditeur et réglages météo).

## Limites de la V1.00

- Stream Deck XL seulement ; pas d'écran tactile ni de molettes.
- Actions Elgato non reprises : Spotify, Météo d'Elgato, plugins tiers.
- Pas de profils multiples ni de changement automatique selon l'application active.
- Pas de mise à jour du micrologiciel (voir plus haut).

## Historique

- **V1.00** (2026-12-23) : première version (OBS, cibles OBSLink, commande réseau, icônes haute définition, vérification du micrologiciel).

## Crédits

Icônes d'interface : [Lucide](https://lucide.dev) (licence ISC). Logos de marque : [Simple Icons](https://simpleicons.org) (CC0) ; Twitch, YouTube, Kick et Facebook sont des marques de leurs propriétaires, utilisées uniquement pour identifier le service. Météo : Open-Meteo (CC BY 4.0). Détail : [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Licence **GNU GPL v3**, © 2026 F5PBG. Sans aucune garantie.

---

<a id="english"></a>
# ElgatoLink V1.00 (English)

A **lightweight** Windows application to drive a **Stream Deck XL** (8 × 4 keys) without Elgato's own software: about **50 MB** of RAM and almost no CPU, versus roughly 1 GB for the original app. A single `.exe`, no installer, no dependency (Windows 10/11 with the built-in .NET Framework 4.8).

> Independent project, not affiliated with Elgato / Corsair. "Stream Deck" is a trademark of Elgato. Tested on a Stream Deck XL (USB `0FD9:008F`). Other models are not supported.

## Features

- **Keys**: open an application (brings it to the front if already running), open a file or folder, website, keyboard shortcut(s), typed text (emoji included), media keys, brightness, sleep, **multi-action** (shortcuts, applications, texts and delays in sequence).
- **Pages and folders**: next/previous page, folders, back to parent.
- **Editor** (tray icon, right-click, "Ouvrir l'éditeur"): 8 × 4 grid, action list on the right (double-click or drag and drop), properties below, title, colour, custom image, copy/paste/clear, move keys by drag and drop.
- **Import of an Elgato Stream Deck profile** (pages, folders, images, titles, shortcuts, multi-actions), automatic on first start or on demand.
- **Weather key** (from [StreamDeckMeteo](https://github.com/F5pbgLudovic/StreamDeckMeteo)): temperature, gusts, pressure, **wind** and **storm** alerts (full-size alert screen, blinking yellow frame, a press silences the alert for 1 h), 6 detail screens, auto loop on long press. 28 forecast sources. Data by [Open-Meteo](https://open-meteo.com) (CC BY 4.0).
- **Device info**: model, serial number and **firmware version**. Firmware updates are deliberately **not** done by ElgatoLink (undocumented protocol, risk of bricking the device): the button opens Elgato's app for that.
- **Icons**: high-definition vector drawings (4× supersampled, JPEG quality 100), real application icons, website favicons, brand logos (Twitch, YouTube, Kick, Facebook).
- **Firmware check**: at start and every 24 h, a balloon tells you when a newer Elgato app (hence a possible firmware) is out.
- Start with Windows (checkbox in the editor).

## OBS Studio

OBS keys (scene, record, pause, stream, virtual camera, replay, mute, source visibility, transition, hotkey) through OBS's WebSocket server (Tools > WebSocket Server Settings), configured in "OBS settings…" (the password is encrypted with Windows DPAPI for your account). Editor: Delete, Ctrl+Z / Ctrl+Y, Ctrl+C / Ctrl+V.

- **Stream** key: black when idle, **bright red** while live. **REC** key: grey button on black, **blinking red** while recording, orange when paused.
- **Multi-output targets** (Twitch = OBS main stream; YouTube, Kick, Facebook… through the [OBSLink](https://github.com/F5pbgLudovic/OBSLink) plugin ≥ 1.13): short press = start/stop, long press (> 0.8 s) = stop. The real state is read from `%APPDATA%\obs-studio\plugin_config\OBSLink\status.json`; with an older plugin ElgatoLink remembers what it asked.

## Network command

"Network command" action: HTTP request (GET, or POST with a body), UDP or TCP message to host:port, optional CR LF.

## Example configuration

The [exemples/](exemples/) folder holds a complete ready-to-use configuration (8 pages: browsers, apps, shortcuts, emojis, links, a 30-key OBS page, weather) with its images. To install it (or restore a backup): quit ElgatoLink, then run `exemples\installer-exemple.ps1` (your current `config.json` is kept as `config.json.avant-exemple`). Then set your OBS password in "OBS settings…", your location on the Weather key, and fix any application path that differs on your PC.

## Usage

1. **Close Elgato's Stream Deck application** (only one program can drive the device).
2. Run `ElgatoLink.exe`. On first start the Elgato profile is imported.
3. Tray icon: left-click (or double-click) = editor, right-click = menu (editor, quit).

Settings and images: `%APPDATA%\ElgatoLink\`.

## Build

```powershell
.\build.ps1        # C# compiler shipped with Windows -> dist\ElgatoLink.exe
```

## Credits

UI icons: [Lucide](https://lucide.dev) (ISC). Brand logos: [Simple Icons](https://simpleicons.org) (CC0); Twitch, YouTube, Kick and Facebook are trademarks of their owners, used only to identify the service. Weather: Open-Meteo (CC BY 4.0). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Licence **GNU GPL v3**, © 2026 F5PBG. No warranty.
