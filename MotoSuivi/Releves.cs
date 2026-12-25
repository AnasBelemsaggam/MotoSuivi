using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MotoSuivi;

public partial class MainWindow
{
    readonly Dictionary<Moto,TextBox> compteurs = new();

    void FermerReleves()
    {
        PointKm.Visibility = Visibility.Collapsed;
        ListeKm.Children.Clear();
        compteurs.Clear();
        ErreurKm.Text = "";
    }

    void DemanderReleves()
    {
        FermerReleves();
        JourKm.Text = $"MotoSuivi    /    {DateTime.Today:dddd dd MMMM yyyy}";
        PointKm.Visibility = Visibility.Visible;
        foreach (var moto in garage.Motos)
        {
            var zone = new StackPanel();
            var ligne = new DockPanel();
            var saisie = new TextBox { Text = moto.Compteur.ToString(), Width = 130,
                FontSize = 18, Padding = new Thickness(7), VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right, MaxLength = 10 };
            System.Windows.Automation.AutomationProperties.SetName(saisie, $"Compteur de {moto} en km");
            compteurs.Add(moto,saisie);
            var unite = Libelle(" km",16,true);
            unite.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(unite,Dock.Right);
            DockPanel.SetDock(saisie,Dock.Right);
            ligne.Children.Add(unite);
            ligne.Children.Add(saisie);
            var nom = new StackPanel();
            nom.Children.Add(Libelle(moto.ToString(),17,true));
            nom.Children.Add(Libelle($"Dernier relevé   {moto.Compteur:N0} km"));
            ligne.Children.Add(nom);
            zone.Children.Add(ligne);
            var bilan = new StackPanel();
            zone.Children.Add(bilan);
            ListeKm.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(9),
                Padding = new Thickness(15), Margin = new Thickness(0,0,6,10), Child = zone });

            void Apercu()
            {
                bilan.Children.Clear();
                ErreurKm.Text = "";
                if (!int.TryParse(saisie.Text,out int km) || km < moto.Compteur)
                {
                    bilan.Children.Add(new TextBlock { Text = $"Entrez au moins {moto.Compteur:N0} km.", Foreground = Brushes.Firebrick });
                    return;
                }
                var operations = moto.Derniers().OrderBy(e => e.Prochain).ToList();
                foreach (var e in operations)
                {
                    string etat = e.Etat(km);
                    if (etat == "À jour") continue;
                    string date = e.Echeance() == null ? "" : $"   •   {e.Echeance():dd/MM/yyyy}";
                    var alerte = Libelle($"{etat}   •   {e.Type} à {e.Prochain:N0} km{date}",14,true);
                    alerte.Foreground = etat == "À prévoir" ? Brushes.SaddleBrown : Brushes.Firebrick;
                    bilan.Children.Add(alerte);
                }
                if (bilan.Children.Count==0)
                {
                    var message = Libelle(operations.Count==0 ? "Aucun entretien programmé." : "Tous les entretiens sont à jour.");
                    message.Foreground = new SolidColorBrush(Color.FromRgb(121,72,45));
                    bilan.Children.Add(message);
                }
            }
            saisie.GotKeyboardFocus += (s,e) => saisie.SelectAll();
            saisie.TextChanged += (s,e) => Apercu();
            Apercu();
        }
        DefilementKm.ScrollToTop();
        compteurs.Values.First().Focus();
    }

    void ValiderReleves(object sender,RoutedEventArgs args)
    {
        if (session == null || Admin || compteurs.Count == 0) return;
        var valeurs = new Dictionary<string,int>();
        foreach (var (moto,saisie) in compteurs)
        {
            if (!int.TryParse(saisie.Text,out int km) || km < moto.Compteur)
            {
                ErreurKm.Text = $"Vérifiez le compteur de {moto}.";
                saisie.Focus();
                saisie.BringIntoView();
                return;
            }
            if (km > moto.Compteur) valeurs.Add(moto.Plaque,km);
        }
        try
        {
            stockage.ReleverEnsemble(session,valeurs);
            garage = stockage.Charger(session);
        }
        catch (ConflitGarageException)
        {
            try { garage = stockage.Charger(session); }
            catch { Deconnexion(sender,args); return; }
            if (garage.Motos.Count==0) { Deconnexion(sender,args); return; }
            DemanderReleves();
            ErreurKm.Text = "Le garage a changé. Vérifiez les nouveaux relevés avant de confirmer.";
            return;
        }
        catch (Exception ex) { ErreurKm.Text = ex.Message; return; }
        FermerReleves();
        Espace.Visibility = Visibility.Visible;
        Menu.SelectedIndex = 0;
        Confirmer("Compteurs vérifiés");
    }
}

public sealed partial class GarageSqlite
{
    public void ReleverEnsemble(Session session,Dictionary<string,int> valeurs)
    {
        if (session==null || session.Admin) throw new UnauthorizedAccessException();
        using var db=Connexion();
        using var transaction=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=transaction;
        VerifierSession(cmd,session);
        if (Version(cmd)!=version) throw new ConflitGarageException();
        foreach (var (plaque,km) in valeurs)
        {
            cmd.Parameters.Clear();
            cmd.CommandText="UPDATE Motos SET Compteur=$km WHERE "+MaMoto+" AND Compteur<$km";
            cmd.Parameters.AddWithValue("$login",session.Identifiant);
            cmd.Parameters.AddWithValue("$p0",plaque);
            cmd.Parameters.AddWithValue("$km",km);
            if (cmd.ExecuteNonQuery()!=1) throw new ConflitGarageException();
        }
        if (valeurs.Count>0)
        {
            cmd.CommandText="PRAGMA user_version="+(version+1);
            cmd.ExecuteNonQuery();
        }
        transaction.Commit();
        if (valeurs.Count>0) version++;
    }
}
