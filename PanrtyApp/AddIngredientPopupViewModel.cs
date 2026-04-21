using CommunityToolkit.Maui.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PanrtyApp.DataBase;

namespace PanrtyApp.ViewModels;

public partial class AddIngredientPopupViewModel : ObservableObject
{
    // Akcja, którą wywołamy z poziomu Code-behind
    public Action<Ingredients?> RequestClose { get; set; }
    
    public List<Ingredients.storagelocation> AllStorageLocations { get; } = 
        Enum.GetValues(typeof(Ingredients.storagelocation)).Cast<Ingredients.storagelocation>().ToList();

    [ObservableProperty]
    string name;

    [ObservableProperty]
    double quantity;

    [ObservableProperty] 
    Ingredients.storagelocation selectedlocation = Ingredients.storagelocation.Pantry;

    [RelayCommand]
    void Save()
    {
        if (string.IsNullOrWhiteSpace(Name)) return;
        
        var ingredient = new Ingredients { Name = Name, Quantity = Quantity,  StorageLocation = selectedlocation };
        RequestClose?.Invoke(ingredient); // Prosimy o zamknięcie z danymi
    }

    [RelayCommand]
    void Cancel()
    {
        RequestClose?.Invoke(null); // Prosimy o zamknięcie bez danych
    }
}