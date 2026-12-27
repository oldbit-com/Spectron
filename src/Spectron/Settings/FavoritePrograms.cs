using System.Collections.Generic;

namespace OldBit.Spectron.Settings;

public class FavoriteProgram : ProgramSettings
{
    public string Path { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public bool IsFolder { get; init; }
    public List<FavoriteProgram> Items { get; init; } = [];
}

public class FavoritePrograms
{
    public List<FavoriteProgram> Items { get; init; } = [];
}