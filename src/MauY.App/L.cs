using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace MauY.App;

/// <summary>
/// Français et anglais. La clé est le texte français ; sans traduction, il reste tel quel.
/// La langue se choisit au démarrage.
/// </summary>
public static class L
{
    public static bool English;

    public static string T(string french) => English ? ToEnglish(french) : french;

    public static string F(string french, params object?[] values) => string.Format(T(french), values);

    public static string ToEnglish(string french)
    {
        if (Words.TryGetValue(french, out var english)) return english;
        // Messages construits ailleurs, avec un nom de fichier ou des fréquences.
        foreach (var (pattern, replacement) in Patterns)
            if (pattern.IsMatch(french)) return pattern.Replace(french, replacement);
        return french;
    }

    public static bool Knows(string french) => Words.ContainsKey(french);

    static readonly (Regex, string)[] Patterns =
    [
        (new(@"^Lecture impossible : (.*)$"), "Cannot play: $1"),
        (new(@"^Conversion impossible : (.*)$"), "Conversion failed: $1"),
        (new(@"^Rééchantillonnage (\d+) → (\d+) Hz$"), "Resampling $1 → $2 Hz"),
    ];

    /// <summary>Traduit les textes écrits dans le XAML, juste après sa lecture.</summary>
    public static void Apply(object node)
    {
        if (!English || node is not DependencyObject element) return;
        if (element is FrameworkElement fe)
        {
            if (fe.ToolTip is string tip) fe.ToolTip = ToEnglish(tip);
            else if (fe.ToolTip is DependencyObject richTip) Apply(richTip);
            if (fe.ContextMenu is { } menu) Apply(menu);
        }
        if (element is TextBlock { Inlines.Count: <= 1 } block && block.Text.Length > 0) block.Text = ToEnglish(block.Text);
        if (element is HeaderedItemsControl { Header: string header } item) item.Header = ToEnglish(header);
        if (element is ContentControl { Content: string content } control) control.Content = ToEnglish(content);
        foreach (var child in LogicalTreeHelper.GetChildren(element)) Apply(child);
    }

    static readonly Dictionary<string, string> Words = new()
    {
        // Fenêtre principale
        ["Arrêter (clic droit : arrêter après le titre)"] = "Stop (right-click: stop after this track)",
        ["Arrêter après le titre en cours"] = "Stop after the current track",
        ["Montrer la pochette du titre sur Discord"] = "Show the track's cover on Discord",
        ["Cherche la pochette sur Deezer : seuls l'artiste et le titre sont envoyés."] = "Looks the cover up on Deezer: only the artist and title are sent.",
        ["Rechercher un titre, un artiste, un album…"] = "Search a title, an artist, an album…",
        ["Rechercher un titre"] = "Search for a track",
        ["Volume"] = "Volume",
        ["Mise à jour disponible"] = "Update available",
        ["Une nouvelle version de MauY-song est prête ({0} Mo). L'application redémarre toute seule ; ta musique et tes réglages sont conservés."] = "A new version of MauY-song is ready ({0} MB). The app restarts by itself; your music and settings are kept.",
        ["Installer"] = "Install",
        ["Plus tard"] = "Later",
        ["Fermer"] = "Close",
        ["Son"] = "Sound",
        ["Transparence"] = "Transparency",
        ["Baisse un curseur pour voir à travers la fenêtre. Chaque fenêtre a son propre réglage."] = "Lower a slider to see through that window. Each window has its own setting.",
        ["Application"] = "Application",
        ["Paroles (plein écran)"] = "Lyrics (full screen)",
        ["Assombrissement"] = "Dimming",
        ["Mini-lecteur"] = "Mini player",
        ["Page du projet sur GitHub"] = "Project page on GitHub",
        ["Discord et mises à jour"] = "Discord and updates",
        ["Afficher le titre écouté sur Discord"] = "Show the track I'm listening to on Discord",
        ["Chercher une mise à jour au démarrage"] = "Check for updates at startup",
        ["Une requête anonyme vers GitHub, rien d'autre n'est envoyé."] = "One anonymous request to GitHub, nothing else is sent.",
        ["Chercher une mise à jour"] = "Check for updates",
        ["Recherche…"] = "Checking…",
        ["Vous avez la dernière version."] = "You have the latest version.",
        ["Une mise à jour est disponible."] = "An update is available.",
        ["Mise à jour"] = "Update",
        ["Téléchargement de la mise à jour…"] = "Downloading the update…",
        ["Installation en cours…"] = "Installing…",
        ["Lance MauY-song.exe pour pouvoir se mettre à jour."] = "Run MauY-song.exe to be able to update.",
        ["Une mise à jour de MauY-song est disponible ({0} Mo). L'installer maintenant ? L'application va redémarrer."] = "A MauY-song update is available ({0} MB). Install it now? The app will restart.",
        ["Mise à jour impossible : {0}"] = "Update failed: {0}",
        ["Précédent"] = "Previous",
        ["Suivant"] = "Next",
        ["Lecture / pause (Espace)"] = "Play / pause (Space)",
        ["Ordre de lecture"] = "Playback order",
        ["Normal"] = "Default",
        ["Répéter la liste"] = "Repeat playlist",
        ["Répéter le titre"] = "Repeat track",
        ["Aléatoire (pistes)"] = "Shuffle (tracks)",
        ["Aléatoire (albums)"] = "Shuffle (albums)",
        ["Sortie audio"] = "Audio output",
        ["Sortie par défaut de Windows"] = "Windows default output",
        ["Réglages"] = "Settings",
        ["Égaliseur et crossfeed"] = "Equalizer and crossfeed",
        ["Exclusif"] = "Exclusive",
        ["Partagé"] = "Shared",
        ["Le lecteur prend la sortie pour lui seul : les autres sons sont coupés."] = "The player takes the output for itself: other sounds are muted.",
        ["Les autres sons du PC restent audibles."] = "Other sounds on the PC stay audible.",
        ["Mini-lecteur toujours au premier plan (Ctrl+M)"] = "Always-on-top mini player (Ctrl+M)",
        ["Plein écran et paroles (F11)"] = "Full screen and lyrics (F11)",
        ["+ Dossier"] = "+ Folder",
        ["Filtres"] = "Filters",
        ["Parcourir par genre, artiste, album"] = "Browse by genre, artist, album",
        ["Rechercher un titre, un artiste, un album…  (Ctrl+F)"] = "Search a title, an artist, an album…  (Ctrl+F)",
        ["Mots libres, ou par champ :\nartiste:gambino   album:\"cache cache\"   genre:rap   format:flac\nannee:>2020   note:>=4   ecoutes:0"]
            = "Free words, or by field:\nartist:gambino   album:\"cache cache\"   genre:rap   format:flac\nyear:>2020   rating:>=4   plays:0",
        ["Choisis le dossier où se trouve ta musique, ou glisse-le ici."] = "Choose the folder that holds your music, or drop it here.",
        ["Ajouter ma musique"] = "Add my music",
        ["Analyse en cours…"] = "Scanning…",
        ["Dossier de musique"] = "Music folder",
        ["Tous les genres"] = "All genres",
        ["Tous les artistes"] = "All artists",
        ["Tous les albums"] = "All albums",
        ["Artiste inconnu"] = "Unknown artist",
        ["Album inconnu"] = "Unknown album",

        // État
        ["● Son intact"] = "● Bit-perfect",
        ["Le fichier est envoyé à la carte son sans modification."] = "The file reaches the sound card unmodified.",
        ["Pour la meilleure qualité, choisis directement ta carte son dans la liste des sorties, puis « Exclusif »."]
            = "For the best quality, pick your sound card itself in the output list, then “Exclusive”.",
        ["Son intact : mode Exclusif, volume à 100 %, ReplayGain coupé, fréquence acceptée par la carte."]
            = "Bit-perfect: Exclusive mode, volume at 100 %, ReplayGain off, sample rate accepted by the card.",
        ["Rien en lecture"] = "Nothing playing",
        ["Mode partagé"] = "Shared mode",
        ["Volume sous 100 %"] = "Volume below 100 %",
        ["ReplayGain activé"] = "ReplayGain on",
        ["Canaux modifiés"] = "Channels changed",
        ["Précision réduite"] = "Reduced bit depth",
        ["DSD converti en PCM"] = "DSD converted to PCM",
        ["Égaliseur activé"] = "Equalizer on",
        ["Crossfeed activé"] = "Crossfeed on",
        ["Sortie virtuelle : le son repasse par un autre logiciel"] = "Virtual output: sound goes through another program",
        ["Arrêté"] = "Stopped",
        ["Pause"] = "Paused",
        ["Lecture"] = "Playing",
        ["Mono"] = "Mono",
        ["Stéréo"] = "Stereo",
        ["{0} canaux"] = "{0} channels",
        ["Fichier introuvable : {0}"] = "File not found: {0}",
        ["Aucune sortie audio disponible."] = "No audio output available.",
        ["Mode exclusif refusé par la sortie audio : passage en partagé."] = "The output refused exclusive mode: switched to shared.",
        ["Sortie audio indisponible : sortie par défaut utilisée."] = "Audio output unavailable: using the default one.",
        ["Ajoute d'abord de la musique."] = "Add some music first.",
        ["Impossible de démarrer mpv."] = "Could not start mpv.",
        ["Impossible d'initialiser mpv."] = "Could not initialise mpv.",
        ["MauY-song ne peut pas démarrer"] = "MauY-song cannot start",

        // Playlists et menus
        ["Bibliothèque"] = "Library",
        ["Mon mix"] = "My mix",
        ["Favoris"] = "Favorites",
        ["Jamais écoutés"] = "Never played",
        ["Titres likés"] = "Liked songs",
        ["Renommer…"] = "Rename…",
        ["Renommer la playlist"] = "Rename playlist",
        ["Supprimer"] = "Delete",
        ["Supprimer la playlist « {0} » ? Les fichiers restent sur le disque."] = "Delete the playlist “{0}”? The files stay on disk.",
        ["Nouvelle playlist ou liste automatique"] = "New playlist or smart list",
        ["Nouvelle playlist…"] = "New playlist…",
        ["Nouvelle playlist"] = "New playlist",
        ["Liste automatique avec la recherche actuelle…"] = "Smart list from the current search…",
        ["Liste automatique"] = "Smart list",
        ["Importer une liste (Spotify, CSV, texte, M3U)…"] = "Import a list (Spotify, CSV, text, M3U)…",
        ["✨ Mon mix (40 titres selon tes goûts)"] = "✨ My mix (40 tracks you should like)",
        ["★ Mes favoris (4 étoiles et plus)"] = "★ My favorites (4 stars and up)",
        ["Annuler"] = "Cancel",
        ["Lire"] = "Play",
        ["Lire ensuite"] = "Play next",
        ["Ajouter à la file d'attente"] = "Add to queue",
        ["Ajouter à la playlist"] = "Add to playlist",
        ["Retirer de la playlist"] = "Remove from playlist",
        ["Note"] = "Rating",
        ["Sans note"] = "No rating",
        ["Propriétés / modifier les tags…"] = "Properties / edit tags…",
        ["Convertir…"] = "Convert…",
        ["Ouvrir l'emplacement du fichier"] = "Show file in folder",

        // Import
        ["Liste de titres à importer"] = "Track list to import",
        ["Listes de titres"] = "Track lists",
        ["Tous les fichiers"] = "All files",
        ["Import impossible"] = "Import failed",
        ["Aucun titre trouvé dans ce fichier."] = "No track found in this file.",
        ["Ce fichier JSON est illisible."] = "This JSON file cannot be read.",
        ["Ce CSV n'a pas de colonne « Track Name » ou « Titre »."] = "This CSV has no “Track Name” or “Title” column.",
        ["Import terminé"] = "Import finished",
        ["{0} : {1} trouvé(s), {2} manquant(s)"] = "{0}: {1} found, {2} missing",
        ["Les titres que tu possèdes sont dans de nouvelles playlists."] = "The tracks you own are in new playlists.",
        ["Aucun de ces titres n'est dans ta bibliothèque."] = "None of these tracks are in your library.",

        // Propriétés
        ["Propriétés"] = "Properties",
        ["Valeurs différentes : laisse vide pour ne rien changer."] = "Different values: leave empty to change nothing.",
        ["{0} (divers)"] = "{0} (mixed)",
        ["Titre"] = "Title",
        ["Artiste"] = "Artist",
        ["Artiste de l'album"] = "Album artist",
        ["Album"] = "Album",
        ["Genre"] = "Genre",
        ["Année"] = "Year",
        ["Piste"] = "Track",
        ["Disque"] = "Disc",
        ["{0} écoute(s)"] = "{0} play(s)",
        ["Enregistrer"] = "Save",
        ["Enregistrer ({0} fichiers)"] = "Save ({0} files)",
        ["Enregistrer modifie les fichiers audio (les tags seulement, pas le son)."] = "Saving changes the audio files (tags only, not the sound).",
        ["Certains fichiers n'ont pas pu être modifiés"] = "Some files could not be changed",

        // Conversion
        ["Convertir"] = "Convert",
        ["{0} titres"] = "{0} tracks",
        ["sans perte, compressé"] = "lossless, compressed",
        ["sans perte, non compressé"] = "lossless, uncompressed",
        ["qualité maximale à débit variable (V0)"] = "best variable bitrate (V0)",
        ["192 kbps, excellent pour un téléphone"] = "192 kbps, great for a phone",
        ["256 kbps"] = "256 kbps",
        ["Dans : {0}"] = "To: {0}",
        ["Choisir le dossier…"] = "Choose folder…",
        ["Dossier des fichiers convertis"] = "Folder for converted files",
        ["Les fichiers d'origine ne sont pas touchés."] = "Original files are left untouched.",
        ["Terminé."] = "Done.",
        ["Terminé, sauf : {0}"] = "Done, except: {0}",

        // Égaliseur
        ["Égaliseur"] = "Equalizer",
        ["Crossfeed (écoute au casque : adoucit la séparation gauche / droite)"] = "Crossfeed (headphones: softens left / right separation)",
        ["Tout à zéro et sans crossfeed, le son n'est pas touché."] = "With everything at zero and no crossfeed, the sound is untouched.",
        ["Remettre à plat"] = "Reset",

        // Réglages
        ["ReplayGain (égalise le volume entre les albums, modifie le son)"] = "ReplayGain (evens out volume between albums, changes the sound)",
        ["Apparence"] = "Appearance",
        ["Opacité de l'application (baisser pour voir à travers)"] = "Application opacity (lower it to see through)",
        ["Image de fond"] = "Background image",
        ["Choisir une image…"] = "Choose an image…",
        ["Image par défaut"] = "Default image",
        ["Assombrissement (lisibilité du texte)"] = "Darkening (text readability)",
        ["Dossiers de musique"] = "Music folders",
        ["Retirer"] = "Remove",
        ["Les fichiers restent sur le disque."] = "The files stay on disk.",
        ["Aucun dossier."] = "No folder.",
        ["Redémarrer pour changer de langue"] = "Restart to change language",

        // Plein écran et mini-lecteur
        ["MauY-song — en cours"] = "MauY-song — now playing",
        ["Chercher en ligne les paroles manquantes (envoie titre, artiste, album et durée à lrclib.net)"]
            = "Search missing lyrics online (sends title, artist, album and duration to lrclib.net)",
        ["Quitter le plein écran (Échap)"] = "Leave full screen (Esc)",
        ["Rien en cours de lecture."] = "Nothing playing.",
        ["Recherche des paroles…"] = "Looking for lyrics…",
        ["Pas de paroles pour ce titre.\nAjoute un fichier .lrc du même nom à côté de la musique."]
            = "No lyrics for this track.\nPut a .lrc file with the same name next to the music.",
        ["Revenir à la grande fenêtre (Échap)"] = "Back to the main window (Esc)",
        ["Rien en cours"] = "Nothing playing",
    };
}
