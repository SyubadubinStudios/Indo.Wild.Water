namespace IndoWildWater.Core.Localization;

public enum Language
{
    Indonesian,
    English,
}

/// <summary>A piece of text in both languages of the game.</summary>
public readonly record struct LocalText(string Id, string En)
{
    public string In(Language language) => language == Language.Indonesian ? Id : En;

    /// <summary>In the language the player chose.</summary>
    public override string ToString() => In(Strings.Language);
}
