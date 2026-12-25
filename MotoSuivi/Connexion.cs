using System;
using System.Windows;
namespace MotoSuivi;
public partial class MainWindow
{
    Comptes comptes;
    Session session;
    bool Admin => session?.Admin == true;
    bool AutoriseAjout() => session != null && (Page == 0 || Page == 1 || Page == 3 || Page == 4 || (Admin && Page == 2));
    bool inscriptionLibre;
    void InscriptionLibre(object sender, RoutedEventArgs e) => AfficherAcces(true);
    void AfficherAcces(bool inscription = false)
    {
        bool premier = comptes.PremierDemarrage();
        bool creation = premier || Admin || inscription;
        inscriptionLibre = inscription && !premier && session == null;
        Inscription.Visibility = creation ? Visibility.Collapsed : Visibility.Visible;
        Coordonnees.Visibility = inscriptionLibre ? Visibility.Visible : Visibility.Collapsed;
        PrenomNouveau.Clear();
        NomNouveau.Clear();
        LibelleLogin.Text = inscriptionLibre ? "Adresse e-mail" : "Identifiant";
        Espace.Visibility = Visibility.Collapsed;
        Acces.Visibility = Visibility.Visible;
        Entete.Text = premier ? "Créer le compte administrateur" : Admin ? "Nouvel utilisateur" : "Connexion";
        Aide.Text = premier ? "Choisissez vos accès. Utilisez exactement 10 caractères pour le mot de passe." :
            Admin ? "Choisissez le propriétaire de la moto. Mot de passe de 10 caractères exactement." :
            "Connectez-vous pour accéder au garage.";
        if (inscriptionLibre)
        {
            Entete.Text = "Créer mon compte";
            Aide.Text = "Choisissez un mot de passe de 10 caractères. Vous pourrez ensuite ajouter votre moto.";
        }
        Affectation.Visibility = Admin ? Visibility.Visible : Visibility.Collapsed;
        Affectation.ItemsSource = Admin ? garage.Proprietaires : null;
        Affectation.SelectedIndex = -1;
        Verification.Visibility = creation ? Visibility.Visible : Visibility.Collapsed;
        Retour.Content = inscriptionLibre ? "Retour à la connexion" : "Annuler";
        Retour.Visibility = Admin || inscriptionLibre ? Visibility.Visible : Visibility.Collapsed;
        ValiderAcces.Content = creation ? "Créer le compte" : "Se connecter";
        ErreurCompte.Text = "";
        NomCompte.Clear();
        Secret.Clear();
        Confirmation.Clear();
        if (inscriptionLibre) PrenomNouveau.Focus(); else NomCompte.Focus();
    }
    void NouveauCompte(object sender, RoutedEventArgs e)
    {
        if (Admin) AfficherAcces();
    }
    void AnnulerCompte(object sender, RoutedEventArgs e)
    {
        if (inscriptionLibre) { AfficherAcces(); return; }
        if (!Admin) return;
        Secret.Clear();
        Confirmation.Clear();
        Acces.Visibility = Visibility.Collapsed;
        Espace.Visibility = Visibility.Visible;
    }
    void ValiderConnexion(object sender, RoutedEventArgs e)
    {
        try
        {
            bool creation = Verification.Visibility == Visibility.Visible;
            if (creation && Secret.Password != Confirmation.Password)
                throw new ArgumentException("Les mots de passe sont différents.");
            var proprio = Affectation.SelectedItem as Proprietaire;
            if (Admin && (proprio == null)) throw new ArgumentException("Choisissez un propriétaire.");
            var compte = inscriptionLibre ? comptes.Inscrire(NomCompte.Text,Secret.Password,PrenomNouveau.Text,NomNouveau.Text) :
                creation ? comptes.Creer(NomCompte.Text, Secret.Password, session, proprio?.Id) :
                comptes.Connecter(NomCompte.Text, Secret.Password);
            if (Admin)
            {
                AnnulerCompte(sender,e);
                Actualiser();
                Succes.Text = "✓ Utilisateur créé";
                delai.Stop();
                delai.Start();
                return;
            }
            garage = stockage.Charger(compte);
            session = compte;
            ConfigurerMenu();
            Identite.Text = (Admin ? "Admin" : "Utilisateur") + "  ·  " + (session.NomComplet ?? session.Identifiant);
            Acces.Visibility = Visibility.Collapsed;
            if (!Admin && garage.Motos.Count > 0) { DemanderReleves(); return; }
            Espace.Visibility = Visibility.Visible;
            Menu.SelectedIndex = 0;
        }
        catch (ArgumentException ex) { ErreurCompte.Text = ex.Message; }
        catch (Exception) { ErreurCompte.Text = "Accès impossible. Vérifiez la base de données."; }
        finally { Secret.Clear(); Confirmation.Clear(); }
    }
    void Deconnexion(object sender, RoutedEventArgs e)
    {
        FermerReleves();
        MotoAgenda.ItemsSource = null;
        LignesAgenda.Children.Clear();
        FiltresAdmin.Children.Clear();
        utilisateurs.Clear();
        session = null;
        garage = null;
        Contenu.Children.Clear();
        lus.Clear();
        avatar = null;
        Table.SelectedItem = null;
        Menu.SelectedIndex = -1;
        Table.ItemsSource = null;
        Recents.Children.Clear();
        MiniChart.Children.Clear();
        Comparaison.Children.Clear();
        Mois.Children.Clear();
        Resume.Text = "";
        Annee.ItemsSource = null;
        Succes.Text = "";
        AfficherAcces();
    }
}
