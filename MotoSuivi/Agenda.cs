using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MotoSuivi;

public partial class MainWindow
{
    // La barre mesure la distance parcourue. La date peut déclencher une alerte avant 100 %.
    static StackPanel Suivi(Moto m, Entretien e)
    {
        int reste=e.Prochain-m.Compteur;
        int intervalle=e.Prochain-e.Km;
        double avance=intervalle>0 ? Math.Clamp((m.Compteur-e.Km)/(double)intervalle,0,1) : reste<=0 ? 1 : 0;
        string etat=e.Etat(m.Compteur);
        string solde=reste<0 ? $"{-reste:N0} km de retard" : reste==0 ? "Seuil atteint" : $"{reste:N0} km restants";
        string date=e.Echeance() is DateTime jour ? $"   •   {jour:dd/MM/yyyy}" : "";
        var zone=new StackPanel();
        zone.Children.Add(Libelle($"{e.Type}   •   {etat}   •   {solde}",15,true));
        var barre=new ProgressBar {
            Maximum=1,Value=avance,Height=8,BorderThickness=new Thickness(0),
            Margin=new Thickness(0,4,0,4),ToolTip="Part de l’intervalle kilométrique parcourue",
            Foreground=etat switch {
                "À jour"=>Brushes.SeaGreen, "À prévoir"=>Brushes.DarkOrange, _=>Brushes.IndianRed }
        };
        barre.SetResourceReference(Control.BackgroundProperty,"Head");
        zone.Children.Add(barre);
        zone.Children.Add(Libelle($"{Math.Floor(avance*100)} % parcourus   •   Échéance à {e.Prochain:N0} km{date}",13));
        return zone;
    }

    bool agendaOccupe;
    void ActualiserAgenda()
    {
        if (!EstAgenda)
        {
            Prochains.Visibility=Visibility.Collapsed;
            return;
        }
        Prochains.Visibility=Visibility.Visible;
        AfficherAgenda((MotoAgenda.SelectedItem as Moto)?.Plaque,null);
    }

    void AfficherAgenda(string plaque,string priorite)
    {
        agendaOccupe=true;
        MotoAgenda.ItemsSource=garage.Motos;
        MotoAgenda.SelectedItem=garage.Motos.FirstOrDefault(m=>m.Plaque==plaque) ?? garage.Motos.FirstOrDefault();
        agendaOccupe=false;
        RemplirAgenda(priorite);
    }

    void ChoisirAgenda(object sender,SelectionChangedEventArgs args)
    {
        if(!agendaOccupe) RemplirAgenda(null);
    }

    void RemplirAgenda(string priorite)
    {
        LignesAgenda.Children.Clear();
        if(MotoAgenda.SelectedItem is not Moto m) { LignesAgenda.Children.Add(Libelle("Ajoutez votre première moto.")); return; }
        var liste=m.Derniers().OrderByDescending(e=>e.Type==priorite)
            .ThenBy(e=>Array.IndexOf(new[]{"En retard","À faire","À prévoir","À jour"},e.Etat(m.Compteur))).ThenBy(e=>e.Prochain);
        foreach(var e in liste)
        {
            var ligne=new DockPanel { Margin=new Thickness(4,10,4,10) };
            var bouton=ActionPour("✓  Marquer comme fait",()=>ConfirmerOperation(m,e));
            bouton.Margin=new Thickness(14,0,0,0);
            bouton.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(bouton,Dock.Right);
            ligne.Children.Add(bouton);
            if(m.Plans.Contains(e))
            {
                var annuler=ActionPour("Annuler le plan",()=>{
                    if(MessageBox.Show($"Annuler le plan {e.Type} pour {m} ?", "Confirmation", MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                        ModifierDonnees(()=>stockage.AnnulerPlan(session,m.Plaque,e.Type));
                },true);
                annuler.Margin=new Thickness(14,5,0,0);
                var actions=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                ligne.Children.Remove(bouton);
                actions.Children.Add(bouton);
                actions.Children.Add(annuler);
                DockPanel.SetDock(actions,Dock.Right);
                ligne.Children.Add(actions);
            }
            ligne.Children.Add(Suivi(m,e));
            LignesAgenda.Children.Add(ligne);
        }
        if(LignesAgenda.Children.Count==0)
            LignesAgenda.Children.Add(Libelle("Ajoutez le premier entretien pour définir son intervalle."));
        ScrollAgenda.ScrollToTop();
    }

    // true = validation rapide, false = formulaire complet, null = annulation.
    bool? ConfirmationRapide(Moto moto,Entretien e)
    {
        var fenetre=new Window { Title="Confirmer l’intervention",Owner=this,Width=490,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,
            Background=Background,Foreground=Foreground,ResizeMode=ResizeMode.NoResize };
        var zone=new StackPanel { Margin=new Thickness(24) };
        fenetre.Content=zone;
        zone.Children.Add(Libelle(e.Type+" • "+moto,19,true));
        zone.Children.Add(Libelle($"Aujourd’hui, le {e.Date:dd/MM/yyyy} à {e.Km:N0} km"));
        string date=e.Echeance()==null?"":$" ou le {e.Echeance():dd/MM/yyyy}";
        zone.Children.Add(Bloc(Libelle($"Prochaine échéance à {e.Prochain:N0} km{date}\nIntervalle repris : {e.Prochain-e.Km:N0} km",16,true)));
        var dernier=moto.DernierEffectue(e.Type);
        if(dernier?.Date==e.Date && dernier.Km==e.Km)
            zone.Children.Add(Libelle("Déjà enregistré aujourd’hui au même kilométrage. Confirmez seulement pour une deuxième intervention."));
        zone.Children.Add(Libelle("Coût facultatif en DH (vide = 0 DH)"));
        var montant=new TextBox { Padding=new Thickness(7) };
        zone.Children.Add(montant);
        var boutons=new WrapPanel();
        bool? resultat=null;
        boutons.Children.Add(ActionPour("Confirmer",()=>{
            var prix=montant.Text.Trim().Replace('.',',');
            if(prix=="")prix="0";
            if(!decimal.TryParse(prix,out decimal cout)||cout<0||cout>999999999||decimal.Round(cout,2)!=cout)
            {MessageBox.Show(fenetre,"Vérifiez le coût.");return;}
            e.Cout=cout;
            resultat=true;fenetre.Close();
        }));
        boutons.Children.Add(ActionPour("Modifier les détails",()=>{resultat=false;fenetre.Close();},true));
        boutons.Children.Add(ActionPour("Annuler",()=>fenetre.Close(),true));
        zone.Children.Add(boutons);
        fenetre.ShowDialog();
        return resultat;
    }
}
