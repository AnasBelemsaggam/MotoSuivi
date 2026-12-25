using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MotoSuivi;

public partial class MainWindow
{
    Dictionary<int,AccesUtilisateur> utilisateurs = new();
    Proprietaire PersonneChoisie => Choix?.Source as Proprietaire;
    AccesUtilisateur CompteChoisi => utilisateurs.GetValueOrDefault(PersonneChoisie?.Id ?? -1);
    ComboBox filtreProprio, filtreMarque, filtreModele, filtreMoto, filtreCategorie, filtreStatut;
    DatePicker debutFiltre, finFiltre;
    bool preparerFiltres;

    static string EtatMoto(Moto m)
    {
        var etats=m.Derniers().Select(e=>e.Etat(m.Compteur)).ToList();
        return new[]{"En retard","À faire","À prévoir","À jour"}.FirstOrDefault(etats.Contains) ?? "Non planifié";
    }
    void ConfigurerAdmin()
    {
        preparerFiltres=true;
        FiltresAdmin.Children.Clear();
        filtreProprio=filtreMarque=filtreModele=filtreMoto=filtreCategorie=filtreStatut=null;
        debutFiltre=finFiltre=null;
        bool filtres=Admin && (Page==1 || Page==4 || (Page==3 && !EstAgenda));
        FiltresAdmin.Visibility=filtres?Visibility.Visible:Visibility.Collapsed;
        ActionsAdmin.Visibility=Admin && Page==2?Visibility.Visible:Visibility.Collapsed;
        void FiltreChange(){if(!preparerFiltres && Admin) Actualiser();}
        ComboBox Liste(string nom,IEnumerable<object> contenu)
        {
            var cb=new ComboBox { Width=176,Padding=new Thickness(6),Margin=new Thickness(0,0,7,6),ToolTip=nom };
            cb.Items.Add(nom);
            foreach(var element in contenu)cb.Items.Add(element);
            cb.SelectedIndex=0;
            cb.SelectionChanged+=(s,e)=>FiltreChange();
            FiltresAdmin.Children.Add(cb);
            return cb;
        }
        DatePicker Jour(string titre)
        {
            var j=new DatePicker{Width=136,ToolTip=titre,Margin=new Thickness(0,0,7,6)};
            FiltresAdmin.Children.Add(Libelle(titre+" "));
            FiltresAdmin.Children.Add(j);
            j.SelectedDateChanged+=(s,e)=>FiltreChange();
            return j;
        }
        if(filtres)
        {
            filtreProprio=Liste("Tous les propriétaires",garage.Proprietaires.OrderBy(p=>p.Nom));
            if(Page==1)
            {
                filtreMarque=Liste("Toutes les marques",garage.Motos.Select(m=>m.Marque).Distinct().OrderBy(x=>x));
                filtreModele=Liste("Tous les modèles",garage.Motos.Select(m=>m.Modele).Distinct().OrderBy(x=>x));
            }
            else filtreMoto=Liste("Toutes les motos",garage.Motos);
            if(Page==3)
            {
                filtreCategorie=Liste("Toutes les catégories",garage.Motos.SelectMany(m=>m.Historique)
                    .Select(e=>e.Categorie).Where(c=>!string.IsNullOrEmpty(c)).Distinct());
                debutFiltre=Jour("Du");
                finFiltre=Jour("Au");
            }
            if(Page==4)filtreStatut=Liste("Toutes les urgences",new[]{"En retard","À faire","À prévoir"});
            var reset=ActionPour("Réinitialiser",()=>{ConfigurerAdmin();Recherche.Clear();Actualiser();},true);
            reset.Margin=new Thickness(0,0,7,6);
            FiltresAdmin.Children.Add(reset);
            if(Page==1)
            {
                void Aller(int index)
                {
                    if(Choix?.Moto is not Moto m){MessageBox.Show(this,"Sélectionnez une moto.");return;}
                    Menu.SelectedIndex=index;
                    filtreMoto.SelectedItem=m;
                    if(index==5) Ouvrir(null);
                }
                var bouton4=ActionPour("Historique",()=>Aller(4),true);
                bouton4.Margin=reset.Margin;
                FiltresAdmin.Children.Add(bouton4);
                var bouton5=ActionPour("Planifier",()=>Aller(5),true);
                bouton5.Margin=reset.Margin;
                FiltresAdmin.Children.Add(bouton5);
            }
        }
        preparerFiltres=false;
    }
    bool MotoFiltree(Moto m) =>
        (filtreProprio?.SelectedItem is not Proprietaire p || p.Id==m.ProprietaireId) &&
        (filtreMoto?.SelectedItem is not Moto moto || moto.Plaque==m.Plaque) &&
        (filtreMarque?.SelectedIndex>0 ? (string)filtreMarque.SelectedItem==m.Marque : true) &&
        (filtreModele?.SelectedIndex>0 ? (string)filtreModele.SelectedItem==m.Modele : true);

    bool LigneFiltree(Ligne l)
    {
        if(!MotoFiltree(l.Moto))return false;
        var e=(Entretien)l.Source;
        if(filtreStatut?.SelectedIndex>0 && (string)filtreStatut.SelectedItem!=e.Etat(l.Moto.Compteur))return false;
        if(filtreCategorie?.SelectedIndex>0 && (string)filtreCategorie.SelectedItem!=e.Categorie)return false;
        return !(e.Date.Date<debutFiltre?.SelectedDate || e.Date.Date>finFiltre?.SelectedDate);
    }
    void SelectionCompte()
    {
        var u=CompteChoisi;
        VoirParc.IsEnabled=PersonneChoisie!=null;
        ChangerEtat.IsEnabled=ChangerSecret.IsEnabled=u!=null;
        ChangerEtat.Content=u?.Actif==false?"Réactiver":"Désactiver";
        LierCompte.IsEnabled=PersonneChoisie!=null && u==null;
        Retrait.IsEnabled=PersonneChoisie!=null && u==null;
    }
    void ParcUtilisateur(object sender,RoutedEventArgs args)
    {
        var p=PersonneChoisie;
        if(!Admin || p==null)return;
        Menu.SelectedIndex=1;
        filtreProprio.SelectedItem=p;
    }
    void LierUtilisateur(object sender,RoutedEventArgs args)
    {
        var p=PersonneChoisie;
        if(!Admin || p==null || CompteChoisi!=null)return;
        AfficherAcces();
        Affectation.SelectedItem=p;
    }
    void EtatUtilisateur(object sender,RoutedEventArgs args)
    {
        var u=CompteChoisi;
        if(!Admin || u==null)return;
        if(MessageBox.Show($"{ChangerEtat.Content} le compte {u.Email} ?","Confirmer",MessageBoxButton.YesNo,
            MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
            ModifierDonnees(()=>comptes.Gerer(session,u.Email,!u.Actif));
    }
    void ResetUtilisateur(object sender,RoutedEventArgs args)
    {
        if(CompteChoisi!=null)DialogueCompte(CompteChoisi);
    }
    void DialogueCompte(AccesUtilisateur acces)
    {
        if(!Admin)return;
        var dialog=new Window {Owner=this,Width=450,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,
            Title=acces==null?"Ajouter un propriétaire":"Réinitialiser le mot de passe"};
        var contenu=new StackPanel{Margin=new Thickness(24)};
        dialog.Content=contenu;
        contenu.Children.Add(Libelle(acces?.Email ?? dialog.Title,18,true));
        TextBox Champ(string nom)
        {
            var t=new TextBox {Padding=new Thickness(6),MaxLength=40};
            if(acces==null){contenu.Children.Add(Libelle(nom));contenu.Children.Add(t);}
            return t;
        }
        var prenom=Champ("Prénom");var nom=Champ("Nom");var mail=Champ("Adresse e-mail");var telephone=Champ("Téléphone");
        PasswordBox Mot(string titre)
        {
            contenu.Children.Add(Libelle(titre));
            var t=new PasswordBox{Padding=new Thickness(6)};
            contenu.Children.Add(t);return t;
        }
        var mot=Mot("Nouveau mot de passe • 10 caractères");
        var confirmation=Mot("Confirmer le mot de passe");
        contenu.Children.Add(ActionPour("Confirmer",()=>{
            try
            {
                if(mot.Password!=confirmation.Password)throw new ArgumentException("Les mots de passe diffèrent.");
                if(acces==null)comptes.Inscrire(mail.Text,mot.Password,prenom.Text,nom.Text,telephone.Text);
                else comptes.Gerer(session,acces.Email,acces.Actif,mot.Password);
                dialog.DialogResult=true;
            }
            catch(Exception erreur){MessageBox.Show(dialog,erreur.Message);}
        }));
        contenu.Children.Add(ActionPour("Annuler",()=>dialog.Close(),true));
        if(dialog.ShowDialog()==true)
        {
            garage=stockage.Charger(session);
            Menu.SelectedIndex=2;Recherche.Clear();Actualiser();
            Confirmer(acces==null?"Propriétaire et compte créés":"Mot de passe modifié");
        }
    }
}
