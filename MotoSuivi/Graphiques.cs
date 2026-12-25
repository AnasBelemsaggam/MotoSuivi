using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MotoSuivi;

public partial class MainWindow
{
    bool sombre;
    void Basculer(object sender, RoutedEventArgs e)
    {
        sombre = !sombre;
        Couleurs(sombre);
        Theme.Content = sombre ? "☀   Mode clair" : "☾   Mode sombre";
    }

    void Couleurs(bool nuit)
    {
        void Peindre(string nom, string clair, string fonce)
        {
            Application.Current.Resources[nom] = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(nuit ? fonce : clair));
        }
        Peindre("AccentTexte", "#79482D", "#EBC486");
        Peindre("Panel", "#FFFCF6", "#38291F");
        Peindre("CanvasColor", "#F5F0E8", "#221913");
        Peindre("Ink", "#30231B", "#FFF4E2");
        Peindre("Muted", "#684F3D", "#E0C7AB");
        Peindre("Head", "#EADFCC", "#503B2D");
    }

    void Periode(object sender, SelectionChangedEventArgs e)
    {
        if (Page == 5) Graphiques(garage.Rechercher(Recherche.Text).ToList());
    }

    void Graphiques(List<Moto> motos)
    {
        if (Annee.SelectedItem is not int annee) return;
        Mois.Children.Clear();
        Comparaison.Children.Clear();
        var operations = motos.SelectMany(m => m.Historique).Where(e => e.Date.Year == annee).ToList();
        var frequent = operations.GroupBy(e => e.Type).OrderByDescending(g => g.Count()).FirstOrDefault();
        var classement = motos.Select(m => new {
            Moto = m, Depense = m.Historique.Where(e => e.Date.Year == annee).Sum(e => e.Cout)
        }).OrderByDescending(x => x.Depense).ToList();
        var maximum = classement.FirstOrDefault();
        Resume.Text = operations.Count == 0 ? "Aucune intervention sur cette période." :
            $"Opération la plus fréquente   {frequent.Key} (×{frequent.Count()})     •     Dépense maximale   {maximum.Moto} ({maximum.Depense:N2} DH)";
        Bilan.Text = $"{annee}    •    {operations.Count} intervention(s)    •    Total   {operations.Sum(e => e.Cout):N2} DH";
        decimal[] totaux = new decimal[12];
        foreach (var e in operations) totaux[e.Date.Month - 1] += e.Cout;
        decimal pic = totaux.Max();
        for (int i = 0; i < 12; i++)
        {
            var date = new DateTime(annee, i+1, 1);
            string montant = $"{totaux[i]:N2}";
            var colonne = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = $"{date:MMMM yyyy} • {montant} DH" };
            colonne.Children.Add(new Viewbox { Height = 19, StretchDirection = StretchDirection.DownOnly,
                Child = new TextBlock { Text = montant, FontSize = 12 } });
            colonne.Children.Add(new Border { Height = pic == 0 ? 0 : 86 * (double)(totaux[i]/pic),
                Background = new SolidColorBrush(Color.FromRgb(184,125,72)), Margin = new Thickness(8,4,8,5), CornerRadius = new CornerRadius(4) });
            colonne.Children.Add(new TextBlock { Text = date.ToString("MMM"), HorizontalAlignment = HorizontalAlignment.Center });
            Mois.Children.Add(colonne);
        }
        foreach (var item in classement)
        {
            var historique = item.Moto.Historique.Where(e => e.Date.Year == annee).ToList();
            decimal moyenne = historique.Count == 0 ? 0 : item.Depense / historique.Count;
            Comparaison.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap,
                Text = $"{item.Moto}    •    {item.Depense:N2} DH    •    {historique.Count} intervention(s)    •    Moyenne {moyenne:N2} DH" });
            Comparaison.Children.Add(new ProgressBar { Height = 9, Margin = new Thickness(0,7,0,15),
                Foreground = new SolidColorBrush(Color.FromRgb(184,125,72)), Maximum = Math.Max(1, (double)maximum.Depense), Value = (double)item.Depense });
        }
    }
}
