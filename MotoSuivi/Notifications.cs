using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MotoSuivi;

public partial class MainWindow
{
    IEnumerable<(Moto moto,Entretien operation,string cle)> AlertesActives()
    {
        foreach(var m in garage.Motos)
            foreach(var e in m.Derniers())
            {
                var etat=e.Etat(m.Compteur);
                if(etat=="À jour") continue;
                yield return (m,e,$"{m.Plaque}|{e.Type}|{e.Prochain}|{e.Echeance():yyyyMMdd}|{etat}");
            }
    }
    void CompterAlertes()
    {
        int n=AlertesActives().Count(x=>!lus.Contains(x.cle));
        NonLus.Text=n.ToString();
        Cloche.ToolTip=$"Notifications non lues • {n}";
    }
    void Notifications(object sender,RoutedEventArgs args)
    {
        if(session==null)return;
        var liste=AlertesActives().OrderBy(x=>lus.Contains(x.cle)).ThenBy(x=>x.operation.Prochain-x.moto.Compteur).ToList();
        var fenetre=new Window {Owner=this,Title="Centre de notifications",Width=570,Height=500,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground};
        var panneau=new DockPanel{Margin=new Thickness(20)};
        fenetre.Content=panneau;
        var titre=Libelle("Notifications",22,true);
        DockPanel.SetDock(titre,Dock.Top);panneau.Children.Add(titre);
        var zone=new StackPanel();
        void Lire(IEnumerable<string> cles)
        {
            var avenir=lus.Concat(cles).Intersect(liste.Select(x=>x.cle)).ToHashSet();
            try{comptes.Lire(session,string.Join("\n",avenir));lus=avenir;CompterAlertes();}
            catch(Exception ex){MessageBox.Show(ex.Message);}
        }
        var tous=ActionPour("Tout marquer comme lu",()=>{Lire(liste.Select(x=>x.cle));fenetre.Close();});
        tous.IsEnabled=liste.Any(x=>!lus.Contains(x.cle));
        DockPanel.SetDock(tous,Dock.Bottom);panneau.Children.Add(tous);
        panneau.Children.Add(new ScrollViewer{Content=zone,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        if(liste.Count==0)zone.Children.Add(Bloc(Libelle("Aucune échéance proche ou dépassée.")));
        foreach(var x in liste)
        {
            var e=x.operation;
            var m=x.moto;
            var carte=new StackPanel();
            carte.Children.Add(Libelle((lus.Contains(x.cle)?"":"●  ")+e.Type+"   •   "+e.Etat(m.Compteur),16,true));
            carte.Children.Add(Libelle(m.ToString()));
            carte.Children.Add(Libelle($"Compteur {m.Compteur:N0} km    •    Échéance {e.Prochain:N0} km"+
                (e.Echeance()==null?"":$"    •    {e.Echeance():dd/MM/yyyy}")));
            carte.Children.Add(ActionPour("Voir dans les alertes",()=>{
                Lire(new[]{x.cle});fenetre.Close();
                Menu.SelectedIndex=5;
                Recherche.Text=m.Plaque;
                var ligne=Table.Items.OfType<Ligne>().FirstOrDefault(l=>l.Source==e);
                if(ligne!=null){Table.SelectedItem=ligne;Table.ScrollIntoView(ligne);}
            }));
            zone.Children.Add(Bloc(carte));
        }
        fenetre.ShowDialog();
    }
}
