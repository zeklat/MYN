using System.Windows;
namespace MYN.Views;
public partial class PromptWindow : Window
{
    public string Response => InputBox.Text;
    public PromptWindow(string prompt, string defaultValue="") { InitializeComponent(); PromptText.Text=prompt; InputBox.Text=defaultValue; InputBox.Focus(); }
    private void Save(object sender,RoutedEventArgs e){ DialogResult=true; }
    private void Cancel(object sender,RoutedEventArgs e){ DialogResult=false; }
}
