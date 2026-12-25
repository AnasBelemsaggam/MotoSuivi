using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MotoSuivi;

public partial class MainWindow
{
    readonly DispatcherTimer delai = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

    void VoirProfil(object sender, RoutedEventArgs args)
    {
        if (Choix?.Moto != null) Montrer(Choix.Moto);
    }

    void Montrer(Moto moto)
    {
        new ProfilMoto(moto, garage.Responsable(moto)) { Owner = this }.ShowDialog();
    }

    void Dashboard()
    {
        Recents.Children.Clear();
        MiniChart.Children.Clear();
        var actions = (from m in garage.Motos from e in m.Historique
                       orderby e.Date descending, e.Km descending select new { m,e }).ToList();
        if (actions.Count == 0)
            Recents.Children.Add(new TextBlock { Text = "Aucune intervention pour le moment." });
        foreach (var a in actions.Take(3))
        {
            var lien = new Button {
                Content = $"{a.e.Date:dd/MM}    {a.m.Plaque}   ·   {a.e.Type}    {a.e.Cout:N2} DH",
                MinHeight = 28, Padding = new Thickness(0,3,0,3), Margin = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = "Voir la fiche"
            };
            lien.SetResourceReference(ForegroundProperty,"Ink");
            lien.Click += (s,e) => Montrer(a.m);
            Recents.Children.Add(lien);
        }

        var debut = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
        decimal[] montants = new decimal[6];
        foreach (var a in actions)
        {
            var d = a.e.Date;
            int i = (d.Year - debut.Year)*12 + d.Month - debut.Month;
            if (i >= 0 && i < 6) montants[i] += a.e.Cout;
        }
        decimal pic = montants.Max();
        for (int i=0; i<6; i++)
        {
            DateTime mois = debut.AddMonths(i);
            var pile = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            pile.Children.Add(new Viewbox { Height=17, StretchDirection=StretchDirection.DownOnly,
                Child = new TextBlock { Text = montants[i].ToString("N2") } });
            pile.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(184,125,72)),
                CornerRadius = new CornerRadius(3), Margin = new Thickness(6,3,6,2),
                Height = pic == 0 ? 2 : Math.Max(2, 44*(double)(montants[i]/pic)) });
            pile.Children.Add(new TextBlock { Text = mois.ToString("MMM"), HorizontalAlignment=HorizontalAlignment.Center });
            var bouton = new Button { Content = pile, Padding = new Thickness(2), Margin = new Thickness(0),
                HorizontalContentAlignment=HorizontalAlignment.Stretch, VerticalContentAlignment=VerticalAlignment.Bottom,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                ToolTip = $"Afficher les interventions de {mois:MMMM yyyy}" };
            bouton.SetResourceReference(ForegroundProperty, "Ink");
            bouton.Click += (s,e) => {
                Menu.SelectedIndex = 4;
                Recherche.Text = mois.ToString("MM/yyyy");
            };
            MiniChart.Children.Add(bouton);
        }
    }
}
