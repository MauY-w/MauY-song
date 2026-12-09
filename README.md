<div align="center">

# MauY-song

**Un lecteur audio Windows dans l'esprit de foobar2000, en plus simple à prendre en main.**
100 % gratuit · sans compte · sans publicité · son intact

*by MauY*

</div>

![Accueil](images/accueil.png)

## Ce que fait l'application

MauY-song lit toute ta musique locale (FLAC, MP3, WAV, AAC, Opus, DSD…) et l'envoie à ta carte son sans y toucher : sortie WASAPI **exclusive**, lecture **sans coupure** entre les titres, rééchantillonneur SoX quand il est inévitable. Autour, une bibliothèque rapide, des listes qui se remplissent toutes seules, l'édition des tags, un convertisseur, des paroles synchronisées et un mini-lecteur.

Tout se passe sur ton ordinateur. Les seules connexions sont facultatives et réglables : la recherche de mises à jour, la recherche de paroles en ligne (désactivée par défaut) et l'affichage sur Discord.

## Fonctionnalités

### Qualité du son
- **Exclusif** : la sortie est réservée au lecteur et suit la fréquence du fichier. **Partagé** : les autres sons du PC restent audibles.
- Badge **● Son intact** : exclusif, volume à 100 %, ReplayGain coupé, aucun rééchantillonnage. Quand il est éteint, au survol, il donne la raison.
- Lecture **gapless** : deux pistes s'enchaînent sans un échantillon en trop.
- Si la sortie est refusée ou débranchée, le lecteur repasse en partagé tout seul et reprend là où il en était.

Vérifié par des tests automatiques : en sortie fichier, un 16 ou 24 bits ressort **à l'identique**, et un rééchantillonnage reste sous -125 dB de défauts.

### Bibliothèque
- Ajoute un dossier ou glisse-le dans la fenêtre : la bibliothèque se met à jour toute seule. Fluide avec 10 000 titres.
- **Recherche** par mots, ou par champ : `artiste:daft annee:>=2000 note:>3 format:flac`.
- **Filtres** en cascade : genre, artiste, album.
- **Étoiles** et **nombre d'écoutes**, gardés par le lecteur sans toucher à tes fichiers.
- **Listes automatiques** qui se remplissent seules : Favoris, Jamais écoutés, ou n'importe quelle recherche.
- **Playlists** classiques, file d'attente, « lire ensuite », ordre normal, répété ou aléatoire.

![Paroles](images/paroles.png)

### Paroles et plein écran
- Paroles synchronisées depuis un fichier `.lrc` du même nom, ou depuis les tags. Un clic sur une ligne t'y emmène.
- **Plein écran** (F11) : grande pochette, paroles qui défilent, fond animé aux couleurs de la pochette.
- Recherche en ligne des paroles manquantes (lrclib.net) : **désactivée par défaut**, à cocher toi-même. Seuls le titre, l'artiste, l'album et la durée sont envoyés.

### Outils
| Outil | Ce qu'il fait |
|---|---|
| **Égaliseur** | 10 bandes avec préampli anti-saturation, plus un crossfeed pour le casque. Coupés par défaut. |
| **Tags** | Clic droit → Propriétés. Le fichier n'est modifié que quand tu cliques sur « Enregistrer ». |
| **Convertisseur** | FLAC, WAV, MP3, Opus ou AAC. Aucun fichier existant n'est écrasé. |
| **Mon mix** | 40 titres tirés selon tes étoiles et tes écoutes, sans deux titres de suite du même artiste. |
| **Import de listes** | Spotify (fichiers de données), CSV, texte « Artiste - Titre » ou M3U : le lecteur retrouve ce que tu possèdes et liste le reste. |

![Égaliseur](images/egaliseur.png)

### Au quotidien
- **Mini-lecteur** (Ctrl+M) : une petite fenêtre toujours au premier plan, avec le temps cliquable, le volume (aussi à la molette) et une loupe pour chercher et lancer un titre.
- **Discord** : ton statut affiche « Écoute … » avec le titre, l'artiste et la progression, comme avec Spotify. Se coupe dans les réglages.
- **Mises à jour intégrées** : l'application détecte une nouvelle version et l'installe en un clic (Réglages → Chercher une mise à jour).
- **Bouton GitHub** à côté de « + Dossier » pour ouvrir la page du projet.
- **Transparence** réglable de 100 % à 30 %, séparément pour l'application, le mini-lecteur et les paroles en plein écran.
- Image de fond au choix, interface en **français ou en anglais**, touches multimédia.

![Mini-lecteur](images/mini.png)

## Installation

1. Va dans l'onglet **Releases** et télécharge `MauY-song-1.0-win-x64.zip`.
2. Décompresse-le, puis double-clique sur `MauY-song.exe`.

Il faut **Windows 64 bits** et le [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (gratuit, de Microsoft).

> **Windows SmartScreen** : au premier lancement, Windows peut afficher « Windows a protégé votre ordinateur ». C'est normal pour un programme non signé. Clique sur **Informations complémentaires**, puis **Exécuter quand même**.

### Vérifier le fichier (facultatif)

Compare l'empreinte SHA-256 du zip téléchargé avec celle-ci :

```
724C376A659CA0B1EBF15ED8B5A69EF733CCF9A7AABABEDEF569CB84F0ACA1C0
```

```powershell
Get-FileHash "MauY-song-1.0-win-x64.zip" -Algorithm SHA256
```

## Pour la meilleure qualité

1. Dans la liste des sorties, choisis la carte son elle-même (pas un câble virtuel ni un mélangeur).
2. Passe en **Exclusif**, volume à 100 %.
3. Règle le volume d'écoute sur la carte son.

Si la carte reste bloquée sur une fréquence, ferme le logiciel qui la tient.

## Confidentialité

- Tout est calculé sur ton PC ; la bibliothèque et les réglages restent dans `%APPDATA%\MauY-song`.
- Le lecteur ne modifie ni ne supprime jamais tes fichiers audio, sauf les tags, quand tu cliques sur « Enregistrer ».
- Aucune télémétrie, aucun compte. Trois connexions possibles, toutes désactivables dans les réglages :
  - **Mises à jour** : une requête anonyme vers GitHub au démarrage, pour savoir si une nouvelle version existe.
  - **Paroles en ligne** (lrclib.net) : désactivées par défaut.
  - **Discord** : le titre écouté est transmis au Discord ouvert sur ton PC, qui l'affiche sur ton profil.
  - **Pochette sur Discord** : l'artiste et le titre sont envoyés à Deezer pour retrouver la pochette. Se coupe séparément.

## Limites actuelles

Pas d'ASIO, DSD converti en PCM, pas de fichiers CUE, pas de calcul du ReplayGain, pas de coverflow, d'analyseur de spectre ni de plugins.

## Compiler

Il faut le SDK .NET 10 et Windows 64 bits. Place `libmpv-2.dll` dans un dossier `native` à la racine (builds Windows de [shinchiro/mpv-winbuild-cmake](https://github.com/shinchiro/mpv-winbuild-cmake)), puis :

```powershell
dotnet test tests/MauY.Tests
dotnet publish src/MauY.App -c Release -r win-x64 --self-contained false -o publish
```

## Licence

GPL, version 3 ou ultérieure : voir [LICENSE](LICENSE) et [THIRD-PARTY.md](THIRD-PARTY.md). L'application s'appuie sur [mpv](https://mpv.io), [FFmpeg](https://ffmpeg.org) et [TagLib#](https://github.com/mono/taglib-sharp).

## Contact

GitHub : [MauY-w](https://github.com/MauY-w)

---

<div align="center"><sub>© MauY</sub></div>

<div align="center">

**English:** a foobar2000-style audio player for Windows with bit-perfect WASAPI exclusive output, gapless playback, smart lists, tag editor, converter, synced lyrics and a mini player. The interface is available in English (Settings → Langue / Language). Download the zip from Releases; .NET 10 Desktop Runtime required.

</div>
