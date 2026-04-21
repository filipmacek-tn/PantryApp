using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PanrtyApp.ViewModels;

namespace PanrtyApp;

public partial class IngredientsPage : ContentPage
{
    public IngredientsPage(IngredientsPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}