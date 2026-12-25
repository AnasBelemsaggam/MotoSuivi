using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MotoSuivi;

public partial class MainWindow
{
    byte[] avatar;
    HashSet<string> lus = new();
    void ConfigurerMenu()
    {
        string[] noms = Admin ? new[]{"Tableau de bord","Motos","Utilisateurs","Entretiens","Historique","Alertes","Statistiques"}
            : new[]{"Mon tableau de bord","Mes motos","Mon profil","Mes entretiens","Historique","Mes alertes","Mes dépenses"};
        for(int i=0;i<noms.Length;i++) ((ListBoxItem)Menu.Items[i]).Content=noms[i];
        Activite.Header=Admin?"Activité du garage":"Mes dépenses et interventions récentes";
        Activite.IsExpanded=Admin && ActualHeight>=715;
        Indicateur.Text=Admin?"Propriétaires":"Ce mois (DH)";
        var pref=comptes.Preferences(session);
        avatar=pref.photo;
        lus=pref.lus.Split('\n',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
    static TextBlock Libelle(string texte,int taille=14,bool gras=false) => new TextBlock {
        Text=texte,FontSize=taille,FontWeight=gras?FontWeights.SemiBold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,4)
    };
    static Button ActionPour(string texte, Action action,bool secondaire=false)
    {
        var b=new Button { Content=texte,Padding=new Thickness(11,8,11,8),Margin=new Thickness(0,6,7,0),
            Background=secondaire?new SolidColorBrush(Color.FromRgb(98,66,47)):new SolidColorBrush(Color.FromRgb(121,72,45)),
            Foreground=Brushes.White };
        b.Click+=(s,e)=>action();
        return b;
    }
    Border Bloc(UIElement enfant)
    {
        var bloc=new Border { Child=enfant,CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Margin=new Thickness(0,0,0,12) };
        bloc.SetResourceReference(BackgroundProperty,"Panel");
        return bloc;
    }
    static Border ImageCarte(byte[] donnees,string initiales,int largeur,int hauteur)
    {
        var fond=new Border { Width=largeur,Height=hauteur,CornerRadius=new CornerRadius(9),
            Background=new LinearGradientBrush(Color.FromRgb(53,37,28),Color.FromRgb(146,91,53),45),
            Margin=new Thickness(0,0,18,0),VerticalAlignment=VerticalAlignment.Top };
        var t=Libelle(initiales,22,true);
        t.Foreground=Brushes.White;t.HorizontalAlignment=HorizontalAlignment.Center;t.VerticalAlignment=VerticalAlignment.Center;
        fond.Child=t;
        if(donnees!=null) try {
            using var f=new MemoryStream(donnees);
            fond.Child=new Image { Source=BitmapFrame.Create(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad),Stretch=Stretch.Uniform };
        } catch (Exception) { t.Text=initiales; }
        return fond;
    }
    void Confirmer(string texte)
    {
        Succes.Text="✓ "+texte;
        delai.Stop();delai.Start();
    }
    void ModifierDonnees(Action action)
    {
        try { action(); Confirmer("Enregistré"); }
        catch(Exception ex) { MessageBox.Show(ex.Message); }
        try { garage=stockage.Charger(session); Actualiser(); }
        catch(Exception ex) { IsEnabled=false;MessageBox.Show(ex.Message); }
    }
    void RetirerPlan(object sender,RoutedEventArgs args)
    {
        var l=Choix;
        if(l?.Source is not Entretien e || !l.Moto.Plans.Contains(e)) return;
        if(MessageBox.Show($"Annuler le plan {e.Type} pour {l.Moto} ? Le dernier entretien reste dans le carnet.",
            "Annuler le plan",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
            ModifierDonnees(()=>stockage.AnnulerPlan(session,l.Moto.Plaque,e.Type));
    }

    void AfficherMotos(List<Moto> motos)
    {
        Contenu.Children.Clear();
        if(motos.Count==0)
        {
            var vide=new StackPanel();
            vide.Children.Add(Libelle(garage.Motos.Count==0?"Votre carnet est prêt":"Aucun résultat",20,true));
            if(garage.Motos.Count==0){
                vide.Children.Add(Libelle("Ajoutez une moto pour suivre les dépenses et programmer le premier entretien."));
                vide.Children.Add(ActionPour("Ajouter ma première moto",()=>Ouvrir(null)));
            }else vide.Children.Add(ActionPour("Effacer la recherche",()=>Recherche.Clear()));
            Contenu.Children.Add(Bloc(vide));
        }
        foreach(var m in motos)
        {
            var carte=new DockPanel();
            var img=ImageCarte(m.Photo,m.Marque.Length>0?m.Marque.ToUpperInvariant():"MOTO",158,126);
            DockPanel.SetDock(img,Dock.Left);carte.Children.Add(img);
            var zone=new StackPanel();
            zone.Children.Add(Libelle($"{m.Marque} {m.Modele}   {m.Annee}",19,true));
            zone.Children.Add(Libelle($"{m.Plaque}    •    {m.Compteur:N0} km    •    {m.Total():N2} DH"));
            var prochain=m.Derniers().OrderBy(e=>Array.IndexOf(new[]{"En retard","À faire","À prévoir","À jour"},e.Etat(m.Compteur)))
                .ThenBy(e=>e.Prochain).FirstOrDefault();
            if(prochain==null) zone.Children.Add(Libelle("Aucun entretien programmé."));
            else zone.Children.Add(Suivi(m,prochain));
            var boutons=new WrapPanel();
            boutons.Children.Add(ActionPour("+ Entretien",()=>Saisir(m,3)));
            boutons.Children.Add(ActionPour("Planifier",()=>Saisir(m,4),true));
            boutons.Children.Add(ActionPour("Détails",()=>Montrer(m),true));
            boutons.Children.Add(ActionPour("Kilométrage",()=>Kilometrage(m,null),true));
            boutons.Children.Add(ActionPour("Modifier",()=>Saisir(m,1),true));
            zone.Children.Add(boutons);carte.Children.Add(zone);
            Contenu.Children.Add(Bloc(carte));
        }
    }
    void Saisir(Moto m,int page)
    {
        if(Admin || !garage.Motos.Contains(m))return;
        var f=new Fiche(garage,page,page==1?m:null,m,personnel:true){Owner=this};
        if(f.ShowDialog()!=true)return;
        ModifierDonnees(()=>{
            if(page==1)stockage.ModifierMoto(session,f.MotoChoisie);
            else if(page==4)stockage.Planifier(session,f.MotoChoisie,f.Plan);
            else stockage.Sauver(garage,session,f.MotoChoisie);
        });
    }

    void AfficherProfil()
    {
        Contenu.Children.Clear();
        var p=garage.Proprietaires.SingleOrDefault();
        if(p==null){ Contenu.Children.Add(Libelle("Aucun propriétaire associé."));return; }
        var zone=new StackPanel();
        byte[] photo=avatar;
        var ligne=new DockPanel();
        var portrait=ImageCarte(photo,p.Prenom.Substring(0,1).ToUpper(),90,80);
        ligne.Children.Add(portrait);
        var titres=new StackPanel();
        titres.Children.Add(Libelle(session.Identifiant,17,true));
        var options=new WrapPanel();
        options.Children.Add(ActionPour("Choisir une photo",()=>{
            var f=new Microsoft.Win32.OpenFileDialog {Filter="Images|*.png;*.jpg;*.jpeg"};
            if(f.ShowDialog(this)!=true)return;
            try {
                var image=new BitmapImage();
                image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=240;
                image.UriSource=new Uri(f.FileName);image.EndInit();
                var jpeg=new JpegBitmapEncoder();jpeg.Frames.Add(BitmapFrame.Create(image));
                using var flux=new MemoryStream();jpeg.Save(flux);photo=flux.ToArray();
                portrait.Child=new Image{Source=image,Stretch=Stretch.Uniform};
            } catch(Exception){MessageBox.Show("Image illisible.");}
        }));
        options.Children.Add(ActionPour("Retirer",()=>{photo=null;portrait.Child=null;},true));
        titres.Children.Add(options);ligne.Children.Add(titres);zone.Children.Add(ligne);
        TextBox Champ(string nom,string valeur){
            zone.Children.Add(Libelle(nom));
            var t=new TextBox{Text=valeur,Padding=new Thickness(7),MaxLength=60};
            zone.Children.Add(t);return t;
        }
        var prenom=Champ("Prénom",p.Prenom);
        var nom=Champ("Nom",p.Nom);
        var tel=Champ("Téléphone",p.Telephone=="Non renseigné"?"":p.Telephone);
        var securite=new StackPanel();
        PasswordBox SecretProfil(string nom){
            securite.Children.Add(Libelle(nom));
            var t=new PasswordBox{Padding=new Thickness(7),MaxLength=256};
            securite.Children.Add(t);return t;
        }
        var actuel=SecretProfil("Mot de passe actuel");
        var prochain=SecretProfil("Nouveau mot de passe • 10 caractères");
        var confirmation=SecretProfil("Confirmer le nouveau mot de passe");
        zone.Children.Add(new Expander{Header="Modifier mon mot de passe",Content=securite,Margin=new Thickness(0,16,0,12),Foreground=Foreground});
        zone.Children.Add(ActionPour("Enregistrer mon profil",()=>{
            try {
                string numero=tel.Text.Trim();
                if(numero!="" && (numero.Count(char.IsDigit)<6 || numero.Count(char.IsDigit)>15 ||
                    numero.Any(c=>!char.IsDigit(c)&&!"+ -()".Contains(c)))) throw new ArgumentException("Vérifiez le téléphone.");
                if(prochain.Password!=confirmation.Password || (actuel.Password!="" && prochain.Password==""))
                    throw new ArgumentException("Vérifiez le nouveau mot de passe et sa confirmation.");
                session=comptes.Profil(session,prenom.Text.Trim(),nom.Text.Trim(),numero==""?"Non renseigné":numero,photo,actuel.Password,prochain.Password);
                avatar=photo;
                Identite.Text="Utilisateur  ·  "+session.NomComplet;
                garage=stockage.Charger(session);
                AfficherProfil();Confirmer("Profil enregistré");
            }catch(Exception ex){MessageBox.Show(ex.Message);}
        }));
        Contenu.Children.Add(Bloc(zone));
    }
}
