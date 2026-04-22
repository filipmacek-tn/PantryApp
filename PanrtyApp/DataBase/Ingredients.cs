using SQLite;
using SQLiteNetExtensions.Attributes;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text;

namespace PanrtyApp.DataBase
{
    public class Ingredients
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public string Name { get; set; }
        public storagelocation StorageLocation { get; set; }
        public double Quantity { get; set; }
        public string Unit { get; set; }
        public DateTime BoughtDate { get; set; }
        public DateTime ExpirationDate { get; set; }
        public string Notes { get; set; }

        public enum storagelocation
        {
            Pantry,
            Fridge,
            Freezer
        }
        
        [ForeignKey(typeof(Categories))]
        public int CategoryId { get; set; }

        [ManyToOne]
        public Categories Category { get; set; }
    }
}
