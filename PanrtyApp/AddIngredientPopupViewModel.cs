using System.Runtime.InteropServices.JavaScript;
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
    string unit;

    [ObservableProperty] 
    DateTime boughtdate = DateTime.Now;

    [ObservableProperty] 
    DateTime selectedExpiryDate =  DateTime.Now;

    [ObservableProperty] 
    string notes;

    [ObservableProperty] private Ingredients.storagelocation selectedlocation;

    [RelayCommand]
    void Save()
    {
        if (string.IsNullOrWhiteSpace(Name)) return;
        
        var ingredient = new Ingredients { Name = Name, Quantity = Quantity, Unit = Unit, StorageLocation = Selectedlocation, BoughtDate = Boughtdate, ExpirationDate = SelectedExpiryDate, Notes = Notes};
        RequestClose?.Invoke(ingredient); // Prosimy o zamknięcie z danymi
    }

    [RelayCommand]
    void Cancel()
    {
        RequestClose?.Invoke(null); // Prosimy o zamknięcie bez danych
    }
}