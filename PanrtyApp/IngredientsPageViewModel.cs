using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Maui.Extensions;
using PanrtyApp.DataBase;

namespace PanrtyApp.ViewModels
{
    public partial class IngredientsPageViewModel : ObservableObject
    {
        private readonly DatabaseService _dbService;

        // Kolekcja, która automatycznie odświeża widok (CollectionView)
        public ObservableCollection<Ingredients> MyIngredients { get; } = new();

        public IngredientsPageViewModel(DatabaseService dbService)
        {
            _dbService = dbService;
            LoadIngredientsCommand.Execute(null);
        }

        [RelayCommand]
        async Task LoadIngredients()
        {
            var items = await _dbService.GetIngredientsAsync();
            MyIngredients.Clear();
            foreach (var item in items) MyIngredients.Add(item);
        }

        [RelayCommand]
        async Task DeleteIngredient(Ingredients ingredient)
        {
            if (ingredient == null) return;
            await _dbService.DeleteIngredientAsync(ingredient);
            MyIngredients.Remove(ingredient);
        }
        
        [RelayCommand]
        async Task OpenAddPopup()
        {
            var popup = new AddIngredientPopup();
            try 
            {
            // ShowPopupAsync zwraca to, co przekazaliśmy w Close() w Popupie
            var result = await Shell.Current.CurrentPage.ShowPopupAsync(popup);

            if (popup.PopupResult is Ingredients newIngredient)
            {
                // 1. Zapis do bazy
                await _dbService.AddIngredientAsync(newIngredient);
                
                // 2. Aktualizacja UI (bez przeładowania całej bazy)
                MyIngredients.Add(newIngredient);
            }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Crash po zamknięciu popupa: {ex}");
            }
        }
    }
}