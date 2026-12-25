using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MotoSuivi;
public class ProfilMoto : Window
{
    public ProfilMoto(Moto moto, Proprietaire responsable)
    {
        Title = "Fiche moto • " + moto.Plaque;
        Width = Math.Min(810, SystemParameters.WorkArea.Width);
        Height = Math.Min(730, SystemParameters.WorkArea.Height * 0.94);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.Resources["CanvasColor"];
        Foreground = (Brush)Application.Current.Resources["Ink"];
        var page = new StackPanel { Margin = new Thickness(24) };
        Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        TextBlock Texte(string texte, int taille = 15, bool gras = false) => new TextBlock {
            Text = texte, FontSize = taille, TextWrapping = TextWrapping.Wrap,
            FontWeight = gras ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0,4,0,5)
        };
        Border Carte(UIElement element) => new Border {
            Background = (Brush)Application.Current.Resources["Panel"], Child = element,
            CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Margin = new Thickness(0,4,0,6)
        };
        var haut = new Grid();
        haut.ColumnDefinitions.Add(new ColumnDefinition());
        haut.ColumnDefinitions.Add(new ColumnDefinition());
        var visuel = new Border { Background = new SolidColorBrush(Color.FromRgb(53,37,28)),
            MinHeight = 190, CornerRadius = new CornerRadius(9), Margin = new Thickness(0,0,18,0) };
        var plaque = Texte(moto.Plaque, 25, true);
        plaque.Foreground = new SolidColorBrush(Color.FromRgb(238,196,137));
        plaque.HorizontalAlignment = HorizontalAlignment.Center;
        plaque.VerticalAlignment = VerticalAlignment.Center;
        visuel.Child = plaque;
        if (moto.Photo != null)
        {
            try
            {
                using var flux = new MemoryStream(moto.Photo);
                var image = BitmapFrame.Create(flux, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                visuel.Child = new Image { Source = image, Height = 210, Stretch = Stretch.Uniform };
            }
            catch (Exception) { plaque.Text += " • Photo illisible"; }
        }
        haut.Children.Add(visuel);
        var infos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(infos,1);
        haut.Children.Add(infos);
        infos.Children.Add(Texte($"{moto.Marque} {moto.Modele}",24,true));
        infos.Children.Add(Texte($"{moto.Plaque}    {moto.Annee}    •    {moto.Compteur:N0} km"));
        infos.Children.Add(Texte(responsable?.ToString() ?? "Aucun propriétaire associé"));
        infos.Children.Add(Texte($"{moto.Total():N2} DH",23,true));
        infos.Children.Add(Texte($"Dépenses pour {moto.Historique.Count} intervention(s)",13));
        page.Children.Add(Carte(haut));
        page.Children.Add(Texte("Prochaines échéances",20,true));
        if (moto.Historique.Count == 0 && moto.Plans.Count == 0) page.Children.Add(Texte("Ajoutez un entretien pour commencer le suivi."));
        foreach (var e in moto.Derniers().OrderBy(e => e.Prochain))
        {
            int reste = e.Prochain - moto.Compteur;
            string distance = reste < 0 ? $"{-reste:N0} km de dépassement" : $"{reste:N0} km restants";
            string date = e.Echeance() == null ? "" : $"   •   {e.Echeance():dd/MM/yyyy}";
            page.Children.Add(Carte(Texte($"{e.Type}   •   {e.Etat(moto.Compteur)}   •   {distance}{date}",15,true)));
        }
        page.Children.Add(Texte("Historique des interventions",20,true));
        foreach (var e in moto.Historique.OrderByDescending(x => x.Date).ThenByDescending(x => x.Km))
        {
            var ligne = new StackPanel();
            ligne.Children.Add(Texte($"{e.Date:dd/MM/yyyy}    •    {e.Type}    •    {e.Cout:N2} DH",16,true));
            ligne.Children.Add(Texte($"{e.Km:N0} km    •    {e.Categorie}"));
            foreach (var champ in new[] { ("Garage",e.Garage), ("Mécanicien",e.Mecanicien), ("Pièces",e.Pieces), ("Notes",e.Notes) })
                if (!string.IsNullOrWhiteSpace(champ.Item2)) ligne.Children.Add(Texte(champ.Item1 + "   " + champ.Item2,14));
            var bloc = Carte(ligne);
            bloc.BorderThickness = new Thickness(4,0,0,0);
            bloc.BorderBrush = new SolidColorBrush(Color.FromRgb(184,125,72));
            page.Children.Add(bloc);
        }
    }
}
