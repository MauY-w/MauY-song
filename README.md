# MauY-song

Lecteur audio Windows dans l'esprit de foobar2000.

**English:** a foobar2000-style audio player for Windows (C# / WPF, libmpv): bit-perfect exclusive output, gapless playback, library, smart lists, tag editor, converter, lyrics, mini player. The interface is available in English (Settings → Langue / Language). To build it, see [Développer / Building](#développer--building).

## Télécharger / Download

Prendre le zip dans les [Releases](https://github.com/MauY-w/MauY-song/releases/latest), le décompresser, puis lancer `MauY-song.exe`. Windows 64 bits et le [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) sont nécessaires. L'exécutable n'est pas signé : Windows peut afficher un avertissement au premier lancement.

Download the zip from [Releases](https://github.com/MauY-w/MauY-song/releases/latest), extract it and run `MauY-song.exe` (64-bit Windows, .NET 10 Desktop Runtime required; the executable is unsigned).

## Utiliser

- **Ajouter sa musique** : bouton « + Dossier », ou glisser des dossiers/fichiers dans la fenêtre.
- **Lire** : double-clic sur un titre. Clic droit : lire ensuite, file d'attente, playlists.
- **Playlists** : onglet « + » ; clic droit sur un onglet pour renommer ou supprimer ; glisser les titres pour réordonner ; Suppr pour retirer.
- **Arrêter après le titre** : clic droit sur le bouton ■.
- **Recherche** : des mots, ou `artiste:daft annee:>=2000 note:>3 format:flac`, avec des guillemets pour une expression.
- **Filtres** : bouton « Filtres » (genre → artiste → album).
- **Listes automatiques** : onglet « + » → à partir de la recherche, ★ Favoris, Jamais écoutés. Elles se remplissent seules.
- **Étoiles et nombre d'écoutes** : gardés par le lecteur, pas écrits dans les fichiers.
- **Tags** : clic droit → Propriétés. Le fichier n'est modifié qu'avec « Enregistrer ».
- **Convertir** : clic droit → Convertir (FLAC, WAV, MP3, Opus, AAC). Aucun fichier existant n'est écrasé.
- **Égaliseur 10 bandes et crossfeed** : bouton égaliseur, coupés par défaut (activés, plus de « Son intact »).
- **Plein écran et paroles** : F11 ou l'icône sur la pochette. Les paroles viennent d'un fichier `.lrc` du même nom, ou des tags. La recherche sur lrclib.net est à cocher soi-même. Clic sur une ligne : aller à cet endroit.
- **Mini-lecteur** : Ctrl+M ou l'icône sur la pochette. Il reste au premier plan ; Échap pour revenir.
- **Mon mix** : onglet « + » → 40 titres tirés selon les étoiles et les écoutes.
- **Importer une liste** : onglet « + » → Importer. Accepte les fichiers de données Spotify (`Playlist1.json`, `YourLibrary.json`), un CSV avec les titres et artistes, un `.txt` « Artiste - Titre » par ligne, ou un `.m3u`. Seuls les titres que vous possédez entrent dans la playlist ; les manquants sont listés.
- **Langue** : ⚙ → Langue / Language (français ou anglais), puis « Redémarrer ».
- **Transparence** : ⚙ → Opacité de l'application, jusqu'à 30 %, pour voir à travers.
- **Image de fond** : ⚙ → Choisir une image.
- **Raccourcis** : Espace, ← →, Ctrl+F, Entrée, touches multimédia.

## Qualité du son

- **Exclusif** : la sortie est réservée au lecteur et suit la fréquence du fichier.
- **Partagé** : les autres sons du PC restent audibles.
- **● Son intact** : exclusif, volume 100 %, ReplayGain coupé, aucun rééchantillonnage. Au survol, la raison quand il est éteint.

### Pour la meilleure qualité

1. Dans la liste des sorties, choisir la carte son elle-même (pas un câble virtuel ni Voicemeeter).
2. Passer en **Exclusif**, volume à 100 %.
3. Régler le volume d'écoute sur la carte son.

Si la carte reste bloquée sur une fréquence (par exemple pendant qu'un mélangeur virtuel tourne), fermer le logiciel qui la tient.

Vérifié par les tests : en sortie fichier, un 16 ou 24 bits ressort à l'identique et deux pistes s'enchaînent sans un échantillon en trop. Quand un rééchantillonnage est inévitable, il utilise SoX (défauts autour de -150 dB).

## Limites actuelles

Pas d'ASIO, DSD converti en PCM, pas de fichiers CUE, pas de calcul du ReplayGain, pas de coverflow, d'analyseur de spectre ni de plugins.

## Développer / Building

Il faut le SDK .NET 10 et Windows 64 bits. Avant de compiler, placer `libmpv-2.dll` dans un dossier `native` à la racine.
Requires the .NET 10 SDK on 64-bit Windows. Before building, put `libmpv-2.dll` in a `native` folder at the root.

    dotnet test tests/MauY.Tests
    dotnet publish src/MauY.App -c Release -r win-x64 --self-contained false -o publish

`native\libmpv-2.dll` (non versionnée) vient des builds Windows de mpv : [shinchiro/mpv-winbuild-cmake](https://github.com/shinchiro/mpv-winbuild-cmake). mpv a sa propre licence.

Les données du lecteur sont dans `%APPDATA%\MauY-song`.

## Licence

GPL, version 3 ou ultérieure : voir [LICENSE](LICENSE) et [THIRD-PARTY.md](THIRD-PARTY.md).
