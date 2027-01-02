namespace AetherVault.Core;

public enum DeckImportSheetKind
{
    Cancelled,
    PasteText,
    PasteLink,
    File
}

/// <summary>What the user chose on the unified Import sheet.</summary>
public sealed class DeckImportSheetResult
{
    public DeckImportSheetKind Kind { get; init; }

    public string? Text { get; init; }

    public string? Url { get; init; }

    public FileResult? File { get; init; }

    public static DeckImportSheetResult Cancelled { get; } = new() { Kind = DeckImportSheetKind.Cancelled };

    public static DeckImportSheetResult FromPasteText(string text) =>
        new() { Kind = DeckImportSheetKind.PasteText, Text = text };

    public static DeckImportSheetResult FromPasteLink(string url) =>
        new() { Kind = DeckImportSheetKind.PasteLink, Url = url };

    public static DeckImportSheetResult FromFile(FileResult file) =>
        new() { Kind = DeckImportSheetKind.File, File = file };
}
