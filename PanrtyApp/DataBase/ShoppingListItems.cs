using SQLite;
using SQLiteNetExtensions.Attributes;
using System;
using System.Collections.Generic;
using System.Text;

namespace PanrtyApp.DataBase
{
    public class ShoppingListItems
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public string Name { get; set; }
        public double Quantity { get; set; }
        public string Unit { get; set; }
        public bool IsChecked { get; set; }


        [ForeignKey(typeof(Categories))]
        public int CategoryId { get; set; }

        [ManyToOne]
        public Categories Category { get; set; }

    }
}
