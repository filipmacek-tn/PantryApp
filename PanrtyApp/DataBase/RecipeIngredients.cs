using SQLite;
using SQLiteNetExtensions.Attributes;
using System;
using System.Collections.Generic;
using System.Text;

namespace PanrtyApp.DataBase
{
    public class RecipeIngredients
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [ForeignKey(typeof(Recipes))]
        public int RecipeId { get; set; }

        [ForeignKey(typeof(Ingredients))]
        public int IngredientId { get; set; }

        [ManyToOne]
        public Ingredients InventoryItem { get; set; }

        public double AmountRequired { get; set; } 
        public string Unit { get; set; }
    }
}
