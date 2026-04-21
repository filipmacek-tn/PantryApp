using CommunityToolkit.Maui.Views;
using PanrtyApp.DataBase;
using PanrtyApp.ViewModels;

namespace PanrtyApp;

public partial class AddIngredientPopup : Popup
{
    public Ingredients? PopupResult { get; private set; }

    public AddIngredientPopup()
    {
        InitializeComponent();
        if (BindingContext is AddIngredientPopupViewModel vm)
        {
            // Przechowujemy wynik i zamykamy popup
            vm.RequestClose = result =>
            {
                PopupResult = result;
                _ = CloseAsync();
            };
        }
    }
}
