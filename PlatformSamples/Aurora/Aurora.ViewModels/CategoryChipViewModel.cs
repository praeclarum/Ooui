using CommunityToolkit.Mvvm.ComponentModel;

namespace Aurora.ViewModels;

/// <summary>A category filter as the explore page shows it: its name and whether it is the active one.</summary>
public partial class CategoryChipViewModel(string name) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    private bool isSelected;
}
