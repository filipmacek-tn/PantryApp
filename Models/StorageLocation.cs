namespace PantryWeb.Models;

public enum StorageLocation
{
    Pantry = 1,
    Fridge = 2,
    Freezer = 3
}

public static class StorageLocationExtensions
{
    public static string ToPolish(this StorageLocation location) => location switch
    {
        StorageLocation.Pantry => "Spiżarnia",
        StorageLocation.Fridge => "Lodówka",
        StorageLocation.Freezer => "Zamrażarka",
        _ => "Spiżarnia"
    };

    public static string ToIcon(this StorageLocation location) => location switch
    {
        StorageLocation.Pantry => "pantry",
        StorageLocation.Fridge => "fridge",
        StorageLocation.Freezer => "freezer",
        _ => "pantry"
    };
}
