using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MotoSuivi;

public partial class MainWindow
{
    void TableauAdmin()
    {
        Contenu.Children.Clear();
        Vide.Visibility=Visibility.Collapsed;
        Bilan.Text="";
        Info.Text="Vue d’ensemble du garage   •   "+DateTime.Today.ToString("dddd dd MMMM yyyy");
        var operations=garage.Motos.SelectMany(m=>m.Historique).ToList();
        var alertes=(from m in garage.Motos from e in m.Derniers()
                     let etat=e.Etat(m.Compteur) where etat!="À jour"
                     orderby etat=="En retard"?0:etat=="À faire"?1:2,e.Prochain-m.Compteur
                     select new {m,e,etat}).ToList();
        var cartes=new UniformGrid{Columns=3};
        void IndicateurAdmin(string label,string valeur,Brush couleur,int page)
        {
            var zone=new StackPanel();
            var titre=Libelle(label,13,true);
            titre.SetResourceReference(ForegroundProperty,"Muted");
            zone.Children.Add(titre);
            zone.Children.Add(Libelle(valeur,23,true));
            var carte=Bloc(zone);
            carte.BorderBrush=couleur;
            carte.BorderThickness=new Thickness(4,0,0,0);
            carte.Margin=new Thickness(0,0,10,10);
            carte.Cursor=System.Windows.Input.Cursors.Hand;
            carte.MouseLeftButtonUp+=(s,e)=>{
                Menu.SelectedIndex=page;
                if(page==5)filtreStatut.SelectedItem=label;
            };
            cartes.Children.Add(carte);
        }
        IndicateurAdmin("Utilisateurs",comptes.Utilisateurs(session).Count.ToString(),new SolidColorBrush(Color.FromRgb(184,125,72)),2);
        IndicateurAdmin("Motos",garage.Motos.Count.ToString(),new SolidColorBrush(Color.FromRgb(196,154,88)),1);
        IndicateurAdmin("Entretiens réalisés",operations.Count.ToString(),new SolidColorBrush(Color.FromRgb(158,97,67)),4);
        IndicateurAdmin("En retard",alertes.Count(a=>a.etat=="En retard").ToString(),Brushes.IndianRed,5);
        IndicateurAdmin("À prévoir",alertes.Count(a=>a.etat=="À prévoir").ToString(),Brushes.DarkOrange,5);
        IndicateurAdmin("Dépenses totales",operations.Sum(e=>e.Cout).ToString("N2")+" DH",new SolidColorBrush(Color.FromRgb(121,72,45)),6);
        Contenu.Children.Add(cartes);

        var graphiques=new UniformGrid{Columns=2};
        var gauche=new StackPanel();
        gauche.Children.Add(Libelle("Interventions par mois",16,true));
        var mois=new UniformGrid {Rows=1,Height=150};
        var date=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(-5);
        var serie=Enumerable.Range(0,6).Select(i=>date.AddMonths(i)).Select(d=>new {
            date=d,total=operations.Count(e=>e.Date>=d && e.Date<d.AddMonths(1))}).ToList();
        foreach(var point in serie)
        {
            var pile=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
            var nombre=Libelle(point.total.ToString(),14,true);
            nombre.HorizontalAlignment=HorizontalAlignment.Center;
            pile.Children.Add(nombre);
            pile.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(184,125,72)),Height=85.0*point.total/Math.Max(1,serie.Max(x=>x.total)),
                Margin=new Thickness(5,1,5,3),CornerRadius=new CornerRadius(4)});
            var label=Libelle(point.date.ToString("MMM"),12);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            pile.Children.Add(label);
            pile.Cursor=System.Windows.Input.Cursors.Hand;
            pile.MouseLeftButtonUp+=(s,e)=>{Menu.SelectedIndex=4;Recherche.Text=point.date.ToString("MM/yyyy");};
            mois.Children.Add(pile);
        }
        gauche.Children.Add(mois);
        var blocGauche=Bloc(gauche);blocGauche.Margin=new Thickness(0,0,10,12);
        graphiques.Children.Add(blocGauche);
        var droite=new StackPanel();
        droite.Children.Add(Libelle("Opérations fréquentes",16,true));
        var types=operations.GroupBy(e=>e.Type).OrderByDescending(g=>g.Count()).Take(5).ToList();
        if(types.Count==0)droite.Children.Add(Libelle("Aucun entretien enregistré."));
        foreach(var type in types)
        {
            droite.Children.Add(Libelle($"{type.Key}    •    {type.Count()}",13));
            droite.Children.Add(new ProgressBar{Height=6,Maximum=types[0].Count(),Value=type.Count(),Foreground=new SolidColorBrush(Color.FromRgb(196,154,88))});
        }
        graphiques.Children.Add(Bloc(droite));
        Contenu.Children.Add(graphiques);
        Contenu.Children.Add(Libelle($"Priorités   •   {alertes.Count(a=>a.etat=="À faire")} à faire maintenant",17,true));
        if(alertes.Count==0)Contenu.Children.Add(Libelle("Aucune alerte active."));
        foreach(var alerte in alertes.Take(5))
        {
            var p=garage.Responsable(alerte.m);
            var ligne=new DockPanel();
            var voir=ActionPour("Voir",()=>{Menu.SelectedIndex=5;Recherche.Text=alerte.m.Plaque;});
            DockPanel.SetDock(voir,Dock.Right);ligne.Children.Add(voir);
            ligne.Children.Add(Libelle($"{alerte.etat}    •    {alerte.e.Type}    •    {alerte.m}\n{p?.Identite() ?? "Non attribuée"}    {p?.Telephone}",14,true));
            Contenu.Children.Add(Bloc(ligne));
        }
    }
}
