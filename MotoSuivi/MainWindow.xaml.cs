using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
namespace MotoSuivi;
public partial class MainWindow : Window
{
    readonly string fichier = CheminGarage.Depuis(AppContext.BaseDirectory);
    readonly GarageSqlite stockage;
    GestionMoto garage;
    // Les deux vues des entretiens utilisent le même formulaire de saisie.
    bool EstAgenda => Menu.SelectedIndex == 3;
    int Page => Menu.SelectedIndex > 3 ? Menu.SelectedIndex - 1 : Menu.SelectedIndex;
    Ligne Choix => Table.SelectedItem as Ligne;
    public class Ligne
    {
        public object Source { get; }
        public Moto Moto { get; }
        public object[] Valeurs { get; }
        public Ligne(object source, Moto moto, params object[] valeurs)
        {
            Source = source;
            Moto = moto;
            Valeurs = valeurs;
        }
    }
    public MainWindow()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        Couleurs(false);
        InitializeComponent();
        var jour=DateTime.Today;
        var veille=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMinutes(1) };
        veille.Tick+=(s,e)=>{
            if(jour==DateTime.Today || session==null || garage==null || !Espace.IsVisible || !IsEnabled) return;
            jour=DateTime.Today;
            Actualiser();
        };
        veille.Start();
        Closed+=(s,e)=>veille.Stop();
        delai.Tick += (s,e) => { Succes.Text = ""; delai.Stop(); };
        try
        {
            stockage = new GarageSqlite(fichier);
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            comptes = new Comptes(fichier);
            AfficherAcces();
            SizeChanged += (s,e) => { if (e.HeightChanged && Admin) Activite.IsExpanded = ActualHeight >= 715; };
            Activated += (s,e) => { if (session != null && (Page == 0 || Page == 4)) Actualiser(); };
        }
        catch (Exception ex)
        {
            IsEnabled = false;
            MessageBox.Show("Lecture impossible. Vérifiez " + fichier + Environment.NewLine + ex.Message);
        }
    }
    void Naviguer(object sender, SelectionChangedEventArgs e)
    {
        if (garage == null) return;
        ConfigurerAdmin();
        Titre.Text = ((ListBoxItem)Menu.SelectedItem).Content.ToString();
        Activite.Visibility = Page == 0 ? Visibility.Visible : Visibility.Collapsed;
        Fait.Visibility = Page == 0 || Page == 4 ? Visibility.Visible : Visibility.Collapsed;
        ReleveKm.Visibility = Page == 1 ? Visibility.Visible : Visibility.Collapsed;
        Profil.Visibility = Page == 1 || Page == 4 ? Visibility.Visible : Visibility.Collapsed;
        if (Page == 0) Titre.Text = "Tableau de bord";
        Ajout.Visibility = AutoriseAjout() && (Admin || Page != 4) && (Page != 3 || EstAgenda) ? Visibility.Visible : Visibility.Collapsed;
        Ajout.Content = Page switch { 2 => "+  Propriétaire", 3 => "+  Entretien", 4 => "+  Planifier", _ => "+  Moto" };
        Edition.Visibility = Retrait.Visibility = Admin && Page >= 1 && Page <= 3 ? Visibility.Visible : Visibility.Collapsed;
        Cartes.Visibility = Page == 0 || Page == 5 ? Visibility.Visible : Visibility.Collapsed;
        Info.Text = Page switch {
            0 => garage.Motos.Count == 0 ? "Commencez par ajouter une moto, puis enregistrez une intervention dans Entretiens." : "Échéances du garage • Les opérations les plus urgentes apparaissent en premier.",
            1 => "Recherchez une plaque, une marque, un modèle ou un propriétaire. Modifiez le compteur pour actualiser les alertes.",
            2 => "Sélectionnez une personne pour gérer son compte ou retrouver ses motos.",
            3 => "Filtrez les entretiens par plaque, opération ou mois (MM/AAAA).",
            4 => "La première limite atteinte déclenche l’alerte. Orange dès 500 km ou 30 jours restants.",
            _ => "Les cartes couvrent tout le garage. Les graphiques suivent l’année et la recherche."
        };
        if (!Admin)
        {
            if (Page == 0) Titre.Text = garage.Motos.Count > 1 ? "Mes motos" : "Ma moto";
            if (Page == 0 || Page == 1 || Page == 2 || Page == 5)
                Info.Text = garage.Motos.Count == 0 ? "Ajoutez votre première moto depuis Motos, puis choisissez Planifier dans Mes motos." :
                    garage.Motos.Count == 1 ? $"Votre moto   •   {garage.Motos[0]}" : string.Join("    •    ", garage.Motos);
        }
        bool perso = !Admin && Page >= 0 && Page <= 2;
        Personnel.Visibility = perso ? Visibility.Visible : Visibility.Collapsed;
        Contenu.Children.Clear();
        Outils.Visibility = EstAgenda || !Admin && (Page == 0 || Page == 2) ? Visibility.Collapsed : Visibility.Visible;
        Retrait.Visibility = Edition.Visibility = Page == 3 || (Admin && (Page == 1 || Page == 2)) ? Visibility.Visible : Visibility.Collapsed;
        if (!Admin && Page == 1) ReleveKm.Visibility = Profil.Visibility = Visibility.Collapsed;
        if (!Admin && Page == 0) Titre.Text = "Bonjour " + (garage.Proprietaires.FirstOrDefault()?.Prenom ?? session.Identifiant);
        if (!Admin && Page == 1) Info.Text = "Recherchez une moto par marque, modèle ou immatriculation.";
        if (!Admin && Page == 2) Info.Text = "Coordonnées et sécurité du compte";
        if (!Admin && Page == 3) Info.Text = "Sélectionnez un entretien pour le corriger ou le supprimer.";
        if (!Admin && Page == 4) Info.Text = "Sélectionnez une alerte pour consulter la fiche ou choisir « Marquer comme fait ».";
        if (!Admin && Page == 5) Info.Text = "Sélectionnez une année pour comparer vos dépenses.";
        if (EstAgenda) Info.Text = "Rappel automatique dès qu’il reste 500 km ou 30 jours. La barre indique la distance parcourue depuis le dernier entretien ou la planification.";
        if(Admin && Page==0)
        {
            Cartes.Visibility=Activite.Visibility=Outils.Visibility=Visibility.Collapsed;
            Personnel.Visibility=Visibility.Visible;
        }
        string titres = Page switch {
            1 => "Plaque|Marque|Modèle|Année|Km|Propriétaire",
            2 => "ID|Nom|Prénom|Téléphone|Motos",
            3 => "Date|Moto|Opération|Relevé (km)|Coût (DH)|Catégorie|Pièces|Garage|Mécanicien|Notes",
            5 => "Moto|Interventions|Total (DH)|Moyenne (DH)",
            _ => "Moto|Opération|Compteur|Prochain (km)|Reste (km)|État|Échéance"
        };
        if(Admin && Page==1) titres+="|État moto";
        if(Admin && Page==2) titres="Nom|Prénom|E-mail|Téléphone|Motos|Statut";
        if(Admin && (Page==4 || Page==0)) titres+="|Propriétaire|Téléphone";
        if(Admin && Page==3 && !EstAgenda) titres+="|Propriétaire";
        Table.Visibility = (Admin && Page==0) || EstAgenda || perso || Page == 5 ? Visibility.Collapsed : Visibility.Visible;
        Rapport.Visibility = Page == 5 ? Visibility.Visible : Visibility.Collapsed;
        if (Page == 5)
        {
            Annee.ItemsSource = garage.Motos.SelectMany(m => m.Historique).Select(x => x.Date.Year)
                .Append(DateTime.Today.Year).Distinct().OrderByDescending(a => a).ToList();
            Annee.SelectedIndex = 0;
        }
        Table.GroupStyle.Clear();
        if(Admin && Page==4) Table.GroupStyle.Add(new GroupStyle { HeaderTemplate=(DataTemplate)Resources["TitreGroupe"] });
        Table.Columns.Clear();
        foreach (string titre in titres.Split('|'))
        {
            int i = Table.Columns.Count;
            var liaison = new Binding($"Valeurs[{i}]");
            if (titre == "État")
            {
                Table.Columns.Add(new DataGridTemplateColumn { Header = titre, Width = 110,
                    CellTemplate = (DataTemplate)Resources["EtatMoto"] });
                continue;
            }
            if (titre == "Date" || titre == "Échéance") liaison.StringFormat = "dd/MM/yyyy";
            if (titre == "Prochain (km)")
            {
                var accent = new Style(typeof(TextBlock));
                accent.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
                liaison.StringFormat = "N0";
                Table.Columns.Add(new DataGridTextColumn { Header = titre, Binding = liaison,
                    ElementStyle = accent, MinWidth = 135, Width = new DataGridLength(135) });
                continue;
            }
            if (titre.EndsWith("(DH)")) liaison.StringFormat = "N2";
            if (titre is "Catégorie" or "Pièces" or "Garage" or "Mécanicien" or "Notes")
            {
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
                style.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(0,6,0,6)));
                int largeur = titre switch { "Catégorie" => 185, "Pièces" => 260, "Notes" => 230, _ => 150 };
                Table.Columns.Add(new DataGridTextColumn {
                    Header = titre, Binding = liaison, ElementStyle = style,
                    MinWidth = largeur, Width = new DataGridLength(largeur)
                });
                continue;
            }
            Table.Columns.Add(new DataGridTextColumn {
                Header = titre, Binding = liaison, MinWidth = titre switch { "Moto" or "E-mail" => 195, "Téléphone" or "État moto" => 135, "Propriétaire" => 170, "Motos" => 65, _ => 100 },
                Width = new DataGridLength(titre == "Moto" ? 2 : 1, DataGridLengthUnitType.Star)
            });
        }
        if (Page == 1) Table.Columns.Insert(0, new DataGridTemplateColumn { Header = "Photo",
            Width = 84, CellTemplate = (DataTemplate)Resources["PhotoMoto"] });
        if(Admin && Page==4){
            Table.Columns[5].DisplayIndex=2;
            Table.Columns[7].DisplayIndex=3;
            Table.Columns[8].DisplayIndex=4;
        }
        Recherche.Clear();
        Actualiser();
    }
    void Actualiser()
    {
        if (Page == 0) Dashboard();
        ActualiserAgenda();
        var lignes = new List<Ligne>();
        var motos = garage.Rechercher(Recherche.Text).ToList();
        Vide.Visibility = Page == 5 ? Visibility.Collapsed : Visibility.Visible;
        
        var rappels = (from m in garage.Motos
                       from e in m.Derniers()
                       let reste = e.Prochain - m.Compteur
                       let etat = e.Etat(m.Compteur)
                       orderby etat == "En retard" ? 0 : etat == "À faire" ? 1 : etat == "À prévoir" ? 2 : 3, reste
                       select new { m, e, reste, etat }).ToList();
        if (!Admin && Page == 0 && rappels.Count == 0) Info.Text = "Commencez par ajouter une moto ou planifier une intervention.";
        if (Page == 0 && rappels.Count > 0)
        {
            var urgent = rappels.First();
            int nombre = rappels.Count(r => r.etat != "À jour");
            Info.Text = nombre == 0 ? "Tous les entretiens sont à jour." :
                $"Rappels ({nombre})   •   {urgent.m}   •   {urgent.e.Type}   •   {urgent.etat}   —   Consultez les alertes.";
        }
        if (Page == 4) Info.Text = "Entretiens à prévoir sous 500 km ou 30 jours, à faire ou en retard.";
        Valeur0.Text = garage.Motos.Count.ToString();
        Valeur1.Text = garage.Proprietaires.Count.ToString();
        Valeur2.Text = rappels.Count(r => r.etat == "En retard" || r.etat == "À faire").ToString();
        Valeur3.Text = garage.Motos.Sum(m => m.Total()).ToString("N2");
        CompterAlertes();
        if (!Admin)
            Valeur1.Text = garage.Motos.SelectMany(m=>m.Historique).Where(e=>e.Date.Year==DateTime.Today.Year &&
                e.Date.Month==DateTime.Today.Month).Sum(e=>e.Cout).ToString("N2");
        if (EstAgenda)
        {
            Table.ItemsSource = null;
            Vide.Visibility = Visibility.Collapsed;
            Bilan.Text = "";
            return;
        }
        if (Page == 5) { Graphiques(motos); return; }
        if(Admin && Page==1) motos=motos.Where(MotoFiltree).ToList();
        if(Admin && Page==2) utilisateurs=comptes.Utilisateurs(session);
        if (Page == 1)
            foreach (Moto m in motos)
                lignes.Add(new Ligne(m, m, m.Plaque, m.Marque, m.Modele, m.Annee, m.Compteur,
                    garage.Responsable(m)?.Identite() ?? "Non attribuée",EtatMoto(m)));
        else if (Page == 2)
            foreach (var p in garage.Proprietaires)
            {
                utilisateurs.TryGetValue(p.Id,out var u);
                lignes.Add(new Ligne(p,null,p.Nom,p.Prenom,u?.Email ?? "—",p.Telephone,
                    garage.Motos.Count(m=>m.ProprietaireId==p.Id),u==null?"Sans compte":u.Actif?"Actif":"Inactif"));
            }
        else if (Page == 3)
        {
            foreach (Moto m in garage.Motos)
                foreach (Entretien e in m.Historique)
                    lignes.Add(new Ligne(e, m, e.Date, m.ToString(), e.Type, e.Km, e.Cout, e.Categorie, e.Pieces, e.Garage, e.Mecanicien, e.Notes,garage.Responsable(m)?.Identite()));
            lignes = lignes.OrderByDescending(l => ((Entretien)l.Source).Date)
                .ThenByDescending(l => ((Entretien)l.Source).Km).ToList();
        }
        else
            foreach (var r in rappels.Where(r => Page != 4 || r.etat != "À jour"))
                lignes.Add(new Ligne(r.e, r.m, r.m.ToString(), r.e.Type, r.m.Compteur, r.e.Prochain,
                    r.reste, r.etat, r.e.Echeance(),garage.Responsable(r.m)?.Identite(),garage.Responsable(r.m)?.Telephone));
        if (Page == 3 && DateTime.TryParseExact(Recherche.Text.Trim(), "MM/yyyy",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime periode))
            lignes = lignes.Where(l => ((Entretien)l.Source).Date.Month == periode.Month &&
                ((Entretien)l.Source).Date.Year == periode.Year).ToList();
        else if (Page != 1 && Page != 5)
            lignes = lignes.Where(l => string.Join(" ", l.Valeurs).Contains(Recherche.Text.Trim(),
                StringComparison.CurrentCultureIgnoreCase)).ToList();
        if(Admin && (Page==3 || Page==4)) lignes=lignes.Where(LigneFiltree).ToList();
        if(Admin && Page==4)
            System.Windows.Data.CollectionViewSource.GetDefaultView(lignes).GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription("Valeurs[5]"));
        Table.ItemsSource = lignes;
        Vide.Text = lignes.Count > 0 ? "" : Recherche.Text.Length > 0 ? "Aucun résultat" :
            Page == 4 ? "Aucune alerte active" : Page == 0 ? "Aucune échéance enregistrée" : "Aucun enregistrement";
        Bilan.Text = $"Résultats affichés   {lignes.Count}";
        if (Page == 0 || Page == 4)
            Bilan.Text += $"     •     En retard   {lignes.Count(l => (string)l.Valeurs[5] == "En retard")}";
        if (Page == 3)
            Bilan.Text += $"     •     Total   {lignes.Sum(l => ((Entretien)l.Source).Cout):N2} DH";
        Selection(null, null);
        if(Admin && Page==0) TableauAdmin();
        if(Admin && Page==4) Bilan.Text += $"     •     À faire   {lignes.Count(l=>(string)l.Valeurs[5]=="À faire")}     •     À prévoir   {lignes.Count(l=>(string)l.Valeurs[5]=="À prévoir")}";
        if (!Admin && Page >= 0 && Page <= 2)
        {
            Vide.Visibility = Visibility.Collapsed;
            Bilan.Text = "";
            if (Page == 2) AfficherProfil();
            else AfficherMotos(motos);
        }
    }
    void Selection(object sender, SelectionChangedEventArgs e)
    {
        Fait.IsEnabled = ReleveKm.IsEnabled = Profil.IsEnabled = Edition.IsEnabled = Retrait.IsEnabled = Choix != null;
        if(Admin && Page==2) SelectionCompte();
        AnnulerPlan.Visibility = Page == 4 && Choix?.Source is Entretien p && Choix.Moto.Plans.Contains(p)
            ? Visibility.Visible : Visibility.Collapsed;
    }
    void Filtrer(object sender, TextChangedEventArgs e)
    {
        if (garage != null) Actualiser();
    }
    void Ajouter(object sender, RoutedEventArgs e)
    {
        if (Admin && Page == 2) DialogueCompte(null);
        else Ouvrir(null);
    }
    void Modifier(object sender, RoutedEventArgs e) => Ouvrir(Choix);
    void DoubleClic(object sender, MouseButtonEventArgs e)
    {
        if (Page >= 1 && Page <= 3 && Choix != null && e.OriginalSource is DependencyObject d
            && ItemsControl.ContainerFromElement(Table, d) is DataGridRow) Ouvrir(Choix);
    }
    void Ouvrir(Ligne l)
    {
        if (!AutoriseAjout() || (l != null && !Admin && Page != 3)) return;
        if ((Page == 3 || Page == 4) && garage.Motos.Count == 0)
        {
            MessageBox.Show("Ajoutez une moto avant de saisir un entretien.");
            return;
        }
        if (!Admin && (Page == 0 || Page == 1) && garage.Proprietaires.Count != 1)
        {
            MessageBox.Show("Contactez l’administrateur pour associer votre compte à un propriétaire.");
            return;
        }
        var fiche = new Fiche(garage, Page, l?.Source, EstAgenda ? MotoAgenda.SelectedItem as Moto : Page == 4 ? Choix?.Moto ?? garage.Motos.FirstOrDefault(MotoFiltree) : l?.Moto, personnel: !Admin) { Owner = this };
        if (fiche.ShowDialog() == true)
        {
            if (!Admin && Page == 3 && l?.Source is Entretien original)
            {
                ModifierDonnees(() => stockage.ModifierEntretien(session,l.Moto.Plaque,original.Id,fiche.MotoChoisie.Historique[0]));
                return;
            }
            if (Page == 4 || (!Admin && (Page == 0 || Page == 1)))
            {
                bool plan = Page == 4;
                try
                {
                    if (plan) stockage.Planifier(session, fiche.MotoChoisie, fiche.Plan);
                    else stockage.AjouterMoto(session, fiche.MotoChoisie);
                    garage = stockage.Charger(session);
                    Menu.SelectedIndex = plan ? 3 : 1;
                    Recherche.Text = fiche.MotoChoisie.Plaque;
                    Actualiser();
                    if (plan) AfficherAgenda(fiche.MotoChoisie.Plaque,fiche.Plan.Type);
                    Info.Text = plan ? $"{fiche.Plan.Type} à prévoir à {fiche.Plan.Prochain:N0} km. Cliquez sur « Marquer comme fait » après l’intervention." :
                        "Moto ajoutée. Planifiez les travaux depuis Motos. Dans Entretiens, enregistrez les travaux réalisés.";
                }
                catch (Exception ex)
                {
                    try { garage = stockage.Charger(session); Actualiser(); } catch { IsEnabled = false; }
                    MessageBox.Show(ex.Message);
                }
                return;
            }
            if (Page == 0) Menu.SelectedIndex = 1;
            Recherche.Clear();
            Sauver(Page == 3 ? fiche.MotoChoisie : null);
            if (EstAgenda && Succes.Text != "") AfficherAgenda(fiche.MotoChoisie.Plaque,fiche.MotoChoisie.Historique[0].Type);
        }
    }
    void Supprimer(object sender, RoutedEventArgs e)
    {
        if (!Admin && Page != 3) return;
        Ligne l = Choix;
        if (l == null) return;
        if(l.Source is Proprietaire pers && utilisateurs.ContainsKey(pers.Id)) { MessageBox.Show("Désactivez le compte pour conserver son historique.");return; }
        string question = Page == 1 ? $"Supprimer {l.Moto} et tout son historique ?" :
            "Supprimer la sélection ? " + string.Join(" · ", l.Valeurs);
        if (MessageBox.Show(question, "Confirmation", MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!Admin && l.Source is Entretien entree)
            {
                ModifierDonnees(() => stockage.SupprimerEntretien(session,l.Moto.Plaque,entree.Id));
                return;
            }
            if (l.Source is Moto m) garage.Supprimer(m);
            if (l.Source is Proprietaire p) garage.Supprimer(p);
            if (l.Source is Entretien entretien) l.Moto.Historique.Remove(entretien);
            Sauver();
        }
        catch (ArgumentException ex) { MessageBox.Show(ex.Message); }
    }
    void Terminer(object sender, RoutedEventArgs args)
    {
        var ligne = Choix;
        if (session == null || (Page != 0 && Page != 4) || ligne?.Source is not Entretien rappel) return;
        var moto = ligne.Moto;
        if (!garage.Motos.Contains(moto) || !moto.Derniers().Contains(rappel)) return;
        ConfirmerOperation(moto,rappel);
    }

    void ConfirmerOperation(Moto moto, Entretien rappel)
    {
        if (session == null || !garage.Motos.Contains(moto) || !moto.Derniers().Contains(rappel)) return;
        var proposition = moto.Proposer(rappel.Type);
        if (proposition != null)
        {
            bool? accord = ConfirmationRapide(moto,proposition);
            if (accord == null) return;
            if (accord == true)
            {
                try { moto.Enregistrer(proposition); }
                catch (ArgumentException ex) { MessageBox.Show(ex.Message); return; }
                MontrerProchain(moto,proposition);
                return;
            }
        }
        var fiche = new Fiche(garage,3,null,moto,rappel) { Owner = this };
        if (fiche.ShowDialog() == true)
        {
            MontrerProchain(moto,moto.Historique[0]);
        }
    }

    void MontrerProchain(Moto moto,Entretien nouveau)
    {
            string date = nouveau.Echeance() == null ? "" : $" ou le {nouveau.Echeance():dd/MM/yyyy}";
            Recherche.Clear();
            Sauver(moto, true);
            if (Succes.Text == "") return;
            Menu.SelectedIndex = 3;
            AfficherAgenda(moto.Plaque,nouveau.Type);
            Info.Text = $"✓ {nouveau.Type} • {moto.Plaque} • Prochaine échéance à {nouveau.Prochain:N0} km{date}.";
    }
    void Kilometrage(object sender, RoutedEventArgs args)
    {
        var moto = sender as Moto ?? Choix?.Moto;
        if (session == null || (Page != 1 && Page != 0) || moto == null || !garage.Motos.Contains(moto)) return;
        var saisie = new TextBox { Text = moto.Compteur.ToString(), Padding = new Thickness(7) };
        var ok = new Button { Content = "Enregistrer le relevé", IsDefault = true, Padding = new Thickness(8),
            Margin = new Thickness(0,12,0,0) };
        var contenu = new StackPanel { Margin = new Thickness(22) };
        contenu.Children.Add(new TextBlock { Text = $"Nouveau compteur en km • {moto.Plaque}", Margin = new Thickness(0,0,0,8) });
        contenu.Children.Add(saisie);
        contenu.Children.Add(ok);
        var dialogue = new Window { Title = "Kilométrage", Owner = this, Width = 370,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.Height, Content = contenu };
        int km = 0;
        ok.Click += (s,e) => {
            if (!int.TryParse(saisie.Text, out km) || km <= moto.Compteur)
                MessageBox.Show(dialogue, $"Entrez une valeur supérieure à {moto.Compteur} km.");
            else dialogue.DialogResult = true;
        };
        if (dialogue.ShowDialog() != true) return;
        try
        {
            stockage.Relever(session,moto.Plaque,km);
            moto.Compteur = km;
            Menu.SelectedIndex = 5;
            Recherche.Text = moto.Plaque;
        }
        catch (Exception ex)
        {
            try { garage = stockage.Charger(session); Actualiser(); }
            catch { IsEnabled = false; }
            MessageBox.Show("Relevé non enregistré. " + ex.Message);
        }
    }
    void Sauver(Moto moto = null, bool fait = false)
    {
        if (!AutoriseAjout() && !(fait && session != null && (Page == 0 || Page == 4))) return;
        try
        {
            stockage.Sauver(garage, session, moto);
            garage = stockage.Charger(session);
            Succes.Text = "✓ Enregistré";
            delai.Stop();
            delai.Start();
        }
        catch (Exception ex)
        {
            Succes.Text = "";
            try { garage = stockage.Charger(session); }
            catch { IsEnabled = false; }
            MessageBox.Show("Modification non enregistrée. " + ex.Message);
        }
        Actualiser();
    }
}
