using SQLite;
using SQLiteNetExtensions.Attributes;
using System;
using System.Collections.Generic;
using System.Text;

namespace PanrtyApp.DataBase
{
    public class Categories
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public string Name { get; set; }

        [OneToMany(CascadeOperations = CascadeOperation.All)]
        public List<Ingredients> Ingredients { get; set; }

        [OneToMany(CascadeOperations = CascadeOperation.All)]
        public List<ShoppingListItems> ShoppingListItems { get; set; }

    }
}
