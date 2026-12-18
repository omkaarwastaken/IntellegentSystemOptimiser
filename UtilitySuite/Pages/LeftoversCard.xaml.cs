using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

// There can be thousands of temporary files and none of their names mean anything to a person, so they're one
// tick box - with the full list there for anyone who wants to see it.
public partial class LeftoversCard : UserControl
{
    public LeftoversCard(CleanUpScan scan, Action changed)
    {
        InitializeComponent();

        SizeText.Text = Words.Size(scan.LeftoverBytes);
        AboutText.Text = $"{Words.Count(scan.LeftoverPaths.Count, "temporary item")} that apps left behind and haven't touched for at least a week. Safe to remove.";
        Files.ItemsSource = scan.LeftoverPaths;

        Include.Checked += (_, _) => changed();
        Include.Unchecked += (_, _) => changed();
    }

    public bool IsIncluded => Include.IsChecked == true;
}
