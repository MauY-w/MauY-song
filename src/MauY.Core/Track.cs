namespace MauY.Core;

public record Track(
    string Path, string Title, string Artist, string AlbumArtist, string Album,
    int Year, int Disc, int Number, TimeSpan Duration,
    string Codec, int Bitrate, int SampleRate, long ModifiedTicks,
    string Genre = "", int Rating = 0, int Plays = 0);
