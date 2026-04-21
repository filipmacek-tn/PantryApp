using SQLite;
using System;
using System.Collections.Generic;
using SQLiteNetExtensionsAsync.Extensions;
using System.Text;
using System.Threading.Tasks;

namespace PanrtyApp.DataBase
{
    public class DatabaseService
    {
        private SQLiteAsyncConnection _db;

        async Task Init()
        {
            if (_db != null)
                return;
            var databasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "recipes.db");
            _db = new SQLiteAsyncConnection(databasePath);
            await _db.CreateTableAsync<Recipes>();
            await _db.CreateTableAsync<Categories>();
            await _db.CreateTableAsync<RecipeIngredients>();
            await _db.CreateTableAsync<ShoppingListItems>();
            await _db.CreateTableAsync<Ingredients>();
        }
        public async Task<List<Recipes>> GetRecipesWithIngredientsAsync()
        {
            await Init();
            // GetAllWithChildrenAsync to metoda z SQLiteNetExtensions
            return await _db.GetAllWithChildrenAsync<Recipes>();
        }
        public async Task<List<Categories>> GetCategoriesWithIngredientsAsync()
        {
            await Init();
            return await _db.GetAllWithChildrenAsync<Categories>();
        }
        public async Task AddIngredientAsync(Ingredients ingredient)
        {
            await Init();
            await _db.InsertAsync(ingredient);
        }
        
        public async Task DeleteIngredientAsync(Ingredients ingredient)
        {
            await Init();
            await _db.DeleteAsync(ingredient);
        }

        public async Task<List<Ingredients>> GetIngredientsAsync()
        {
            await Init();
            return await _db.Table<Ingredients>().ToListAsync();
        }

// Opcjonalnie: Uniwersalna metoda zapisu dla wszystkiego
        public async Task SaveItemAsync<T>(T item) where T : new()
        {
            await Init();
            await _db.InsertAsync(item);
        }

    }
}
