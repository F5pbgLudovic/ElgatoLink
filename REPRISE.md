# REPRISE – ElgatoLink (lire ce fichier seulement pour reprendre)

**État** : V1.00 faite 2026-12-23, essayée sur la vraie touche par l'utilisateur ("C'est bon"). Publication GitHub : voir en bas. Prochaine version : 1.01.

## Quoi
App Windows C# (.NET Framework 4.8, un seul exe, `csc` de Windows via `build.ps1`) qui remplace l'application Stream Deck d'Elgato pour un **Stream Deck XL** (USB 0FD9:008F, 8×4 touches, JPEG 96×96). ~50 Mo RAM. Dossier `J:\claude\ElgatoLink`.

## Fichiers (src\)
- `Hid.cs` HID natif (SetupDi, 2 handles lecture/écriture, `CancelIoEx` à la fermeture). `Deck.cs` protocole XL V2 : image = rapports 1024 octets (`02 07 touche fin lenLo lenHi pageLo pageHi` + 1016 octets), JPEG tourné de 180°, états des touches = octets 4..35 du rapport 1, luminosité = feature `03 08 %`, version micrologiciel = feature 5 (texte dès l'octet 6), série = feature 6 (dès 2). Reconnexion toutes les 2 s.
- `Model.cs` config JSON (`%APPDATA%\ElgatoLink\config.json`, images PNG dans `images\`), `Log` → `elgatolink.log`.
- `Importer.cs` profil Elgato (ProfilesV3 : `manifest.json` par page, clés "col,row"). Correspondances : openapp→app, hotkey, multimedia idx (0 préc, 1 lecture, 2 suiv, 4 muet, 5 vol+, 6 vol−), keybrightness idx (0 +, 1 −), sleep, openchild→folder, backtoparent, multiactions.routine→multi, météo F5PBG→weather. Spotify/Météo Elgato ignorés.
- `Actions.cs` exécution (keybd_event, SendInput unicode, amène l'appli au premier plan). `KeyRender.cs` dessin des touches statiques. `Controller.cs` pages/dossiers/veille/luminosité, dessin différentiel (compare les JPEG).
- `Svg.cs` mini rendu SVG (sous-ensemble : g/rect/circle/line/polygon/path avec arcs/text+tspan/dégradé vertical) vers GDI+. `WeatherData.cs` Open-Meteo + `Analyse`. `WeatherKey.cs` logique/minuteries/appuis, `WeatherView.cs` les SVG (portés du plugin JS StreamDeckMeteo V1.03, mêmes coordonnées en 144 px, réduits à 96).
- `EditorForm.cs` éditeur (+ `HotkeyDialog`, `Autostart`), `WeatherSettingsForm.cs` (+ classe `UI` thème sombre), `DeviceForm.cs` (« La touche… »), `Apercu.cs` modes `--apercu` / `--apercu-editeur` (PNG sans la touche), `Program.cs` (mutex, icône zone de notification).

## Méthode
- Compiler : `.\build.ps1` (variable `EL_OUT` = autre dossier de sortie, utile quand l'exe tourne).
- Essais sans la touche : `ElgatoLink.exe --apercu <dossier>` puis lire les PNG.
- Déployer : fermer ElgatoLink, copier `dist\ElgatoLink.exe` vers `%LOCALAPPDATA%\Programs\ElgatoLink\` (copie lancée au démarrage de Windows, clé Run `ElgatoLink`), relancer.
- L'application Elgato doit rester fermée (son démarrage auto et celui de « Volume Controller SD plugin » ont été retirés de Run le 2026-12-23). Sauvegarde du profil Elgato : `J:\claude\ElgatoLink-sauvegarde-profil-Elgato-2026-12-23.zip`.

## Pièges
- Aucune bibliothèque JSON : `JavaScriptSerializer` (`DeserializeObject` rend `object[]`, pas `ArrayList`).
- Pas de `AutomaticDecompression` sur la requête Open-Meteo (erreur de bloc deflate).
- Un fichier `.cs` très long ne passe pas par un heredoc bash : utiliser l'outil Write.
- Ne pas appeler l'URL `discovery.elgato.com/vsd2/...` (renvoie les adresses du réseau local). Pas de point public pour la dernière version du micrologiciel trouvé ; la mise à jour du micrologiciel est volontairement laissée à l'application Elgato.
- Captures du README : ne pas montrer la commune de l'utilisateur ni ses applications.

## Ajouts du 2026-12-23 (version toujours V1.00)
- OBS Studio : src\ObsClient.cs (obs-websocket 5, auth SHA256, reconnexion 5 s) + src\ObsKey.cs (icônes par catégorie, états vert/rouge/orange). Réglages OBS… dans l'éditeur. Essai : `ElgatoLink.exe --test-obs <dossier>` (faux serveur local). Essayé en réel : les touches fonctionnent (confirmé par l'utilisateur). Page 4 = 30 touches OBS (coins bas = précédent/suivant).
- Éditeur : Suppr, Ctrl+Z/Ctrl+Y, Ctrl+C/V ; suit la page affichée sur le deck ; ElgatoLink rouvre la dernière page (Cfg.LastPage).
- Piège : Frame() ne doit jamais interroger OBS (boucle Raise → redessin → requête).
- Piège : modifier config.json seulement ElgatoLink fermé ; l'utilisateur réorganise ses touches lui-même, relire avant d'éditer ; édits multilignes avec Python.

- Icônes d'application : IShellItemImageFactory 256 px (KeyRender.ShellIcon), Update.exe → exe installé à côté ; rendu des touches à 4x (KeyRender.Hd), JPEG qualité 100.
- Vérif micrologiciel (src\FwCheck.cs) : micrologiciels embarqués dans l'app Elgato (aucun point public) → au démarrage +30 s puis toutes les 24 h, compare la dernière version de l'app Elgato (gc-updates.elgato.com app-version-check) à la version installée/déjà signalée (Cfg.FwAppSeen) et affiche une bulle. Bulle NON essayée en réel (seul le cas « à jour » l'a été).
- Touches « site web » sans image : favicon téléchargée directement depuis le site (src\Favicon.cs, cache %APPDATA%\ElgatoLink\favicons, échec = fichier .none ; TLS 1.2 forcé). Essai : `--test-favicon <png>`.
- Action « Commande réseau » (type net : Path=http/udp/tcp, Exec=URL ou hôte:port, Text=contenu, Enter=CR LF) dans Actions.NetSend ; essai `--test-net <txt>` (écouteurs locaux) OK.
- Cibles OBSLink (YouTube/Kick/Facebook) : commande obs « target », Args = id de la cible (obs-multi-rtmp.json du profil OBS), déclenche le raccourci OBS `obs-multi-rtmp.start|stop.<id>` (TriggerHotkeyByName). OBSLink ne renvoie PAS l'état : ElgatoLink retient ce qu'il a demandé (ObsClient.TargetOn, vidé à la reconnexion) ; appui long > 0,8 s = arrêter. Twitch = flux principal d'OBS (commande stream). OBSLink 1.13 (publiée 2026-12-23, tag v1.13) écrit l'état réel dans %APPDATA%\obs-studio\plugin_config\OBSLink\status.json (obs_pid + cibles id/name/state) : ElgatoLink le lit chaque seconde (ObsClient.ReadTargetStatus) ; sans ce fichier (plugin plus ancien) il retombe sur l'état demandé. 1.13 NON installée dans OBS ni essayée à la publication. Touches à titre sur 2 lignes : dessin réduit à 70 %.
- Logos Twitch/YouTube/Kick/Facebook : PNG 256 px (Simple Icons, CC0, rastérisés par Edge) dans assets\, embarqués dans l'exe par build.ps1 (/resource logo-*.png), couleurs de marque au repos (fond noir), blancs en direct (fond rouge).
- Icônes de toutes les touches : Lucide (ISC) rasterisé en PNG 256 px blanc (assets\ic-*-w.png, -r = rouge pour muet) via KeyRender.Pic/Res ; Glyph (touches système) et ObsKey.Symbol les utilisent, ancien dessin GDI gardé en repli. Pour ajouter une icône : SVG Lucide (unpkg lucide-static) -> HTML -> `msedge --headless --screenshot` fond transparent -> assets, puis build.

## Idées pour la suite
Profils multiples / selon l'application active, glisser-déposer d'un .exe dans la grille, icône du `.exe` Windows Store, mise à jour automatique d'ElgatoLink par GitHub, appuis longs configurables.
