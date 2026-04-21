using SQLite;
using SQLiteNetExtensions.Attributes;
using System;
using System.Collections.Generic;
using System.Text;

namespace PanrtyApp.DataBase
{
    public class Recipes
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Instructions { get; set; }
        public bool IsFavorite { get; set; }

        [OneToMany(CascadeOperations = CascadeOperation.All)]
        public List<RecipeIngredients> RecipeIngredients { get; set; }
    }
}
