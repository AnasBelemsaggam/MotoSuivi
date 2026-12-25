using System;
using System.Linq;
using System.Windows.Media.Imaging;
using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MotoSuivi;
public class Fiche : Window
{
    readonly StackPanel champs = new StackPanel { Margin = new Thickness(24) };
    public Moto MotoChoisie { get; private set; }
    public Entretien Plan { get; private set; }
    readonly GestionMoto garage;
    Action valider;
    public Fiche(GestionMoto gestion, int page, object source, Moto moto, Entretien rappel = null, bool personnel = false)
    {
        garage = gestion;
        Width = 460;
        MaxHeight = SystemParameters.WorkArea.Height * 0.93;
        Background = (Brush)Application.Current.Resources["Panel"];
        Foreground = (Brush)Application.Current.Resources["Ink"];
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontSize = 14;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("fr-FR");
        var panneau = new DockPanel();
        Content = panneau;
        var actions = new StackPanel { Margin = new Thickness(24,6,24,18) };
        DockPanel.SetDock(actions, Dock.Bottom);
        panneau.Children.Add(actions);
        panneau.Children.Add(new ScrollViewer { Content = champs, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Title = (source == null ? "Ajouter" : "Modifier") + (page switch {
            2 => " un propriétaire", 3 => " un entretien", _ => " une moto" });
        if (page == 4) Title = "Planifier un entretien";
        if (rappel != null) Title = rappel.Type + " • Entretien effectué";
        champs.Children.Add(new TextBlock { Text = Title, FontSize = 22,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,0,0,18) });
        if (page == 2) Propriétaire(source as Proprietaire);
        else if (page == 3) Intervention(source as Entretien, moto, rappel);
        else if (page == 4) Prevoir(moto);
        else Vehicule(moto, personnel);
        var erreurSaisie = new TextBlock { TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.DarkRed, Background = Brushes.MistyRose, Padding = new Thickness(8),
            Margin = new Thickness(0,0,0,8), Visibility = Visibility.Collapsed };
        actions.Children.Add(erreurSaisie);
        var bouton = new Button { Content = rappel == null ? "Enregistrer" : "Confirmer et programmer le rappel", IsDefault = true, Height = 40,
            Background = new SolidColorBrush(Color.FromRgb(121,72,45)), Foreground = Brushes.White };
        bouton.Click += (s, e) => {
            try { valider(); DialogResult = true; }
            catch (ArgumentException erreur) { erreurSaisie.Text = erreur.Message; erreurSaisie.Visibility = Visibility.Visible; }
        };
        actions.Children.Add(bouton);
        actions.Children.Add(new Button { Content = "Annuler", IsCancel = true, Height = 34,
            Margin = new Thickness(0,6,0,0) });
    }
    T Champ<T>(string nom, T controle) where T : Control
    {
        champs.Children.Add(new TextBlock { Text = nom });
        controle.Margin = new Thickness(0,4,0,12);
        controle.Padding = new Thickness(6);
        champs.Children.Add(controle);
        return controle;
    }
    TextBox Texte(string nom, object valeur) =>
        Champ(nom, new TextBox { Text = valeur?.ToString(), MaxLength = 60 });
    static string Obligatoire(TextBox zone)
    {
        if (zone.Text.Trim() == "")
        {
            zone.Focus();
            zone.BringIntoView();
            throw new ArgumentException("Le champ sélectionné est obligatoire.");
        }
        return zone.Text.Trim();
    }
    static int Nombre(TextBox zone)
    {
        if (!int.TryParse(zone.Text, out int n) || n < 0)
            throw new ArgumentException("Entrez un nombre entier positif ou nul.");
        return n;
    }
    void Vehicule(Moto m, bool personnel)
    {
        byte[] photo = m?.Photo;
        var importer = Champ("Photo facultative", new Button { Content = photo == null ? "Choisir une photo…" : "Changer la photo…" });
        importer.Click += (s, e) => {
            var fichier = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png" };
            if (fichier.ShowDialog(this) != true) return;
            try {
                using var flux = File.OpenRead(fichier.FileName);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 480;
                image.StreamSource = flux;
                image.EndInit();
                var jpeg = new JpegBitmapEncoder();
                jpeg.Frames.Add(BitmapFrame.Create(image));
                using var resultat = new MemoryStream();
                jpeg.Save(resultat);
                photo = resultat.ToArray();
                importer.Content = "Photo sélectionnée · Modifier";
            } catch (Exception) { MessageBox.Show("Image illisible."); }
        };
        var retirer = new CheckBox { Content = "Retirer la photo", Margin = new Thickness(0,0,0,10) };
        champs.Children.Add(retirer);
        var plaque = Texte("Immatriculation", m?.Plaque);
        if (personnel && m != null)
        {
            plaque.IsReadOnly = true;
            plaque.ToolTip = "Pour corriger une immatriculation, contactez l’administrateur.";
        }
        var marque = Texte("Marque", m?.Marque);
        var modele = Texte("Modèle", m?.Modele);
        var annee = Texte("Année (facultatif)", m?.Annee);
        var compteur = Texte("Compteur actuel (km)", m?.Compteur);
        var choix = Champ("Propriétaire", new ComboBox());
        choix.Items.Add("Non attribuée");
        foreach (var p in garage.Proprietaires) choix.Items.Add(p);
        choix.SelectedIndex = 0;
        if (personnel)
        {
            choix.SelectedItem = garage.Proprietaires.Single();
            choix.IsEnabled = false;
        }
        if (m != null && garage.Responsable(m) != null) choix.SelectedItem = garage.Responsable(m);
        valider = () => {
            int? a = annee.Text.Trim() == "" ? null : Nombre(annee);
            if (a < 1885 || a > DateTime.Today.Year + 1) throw new ArgumentException("Année non valide.");
            MotoChoisie = new Moto {
                Photo = retirer.IsChecked == true ? null : photo, Plaque = Obligatoire(plaque).ToUpperInvariant(), Marque = Obligatoire(marque),
                Modele = Obligatoire(modele), Annee = a, Compteur = Nombre(compteur),
                ProprietaireId = (choix.SelectedItem as Proprietaire)?.Id
            };
            garage.AjouterOuModifier(MotoChoisie, m);
        };
    }
    void Propriétaire(Proprietaire ancien)
    {
        var nom = Texte("Nom", ancien?.Nom);
        var prenom = Texte("Prénom", ancien?.Prenom);
        var telephone = Texte("Téléphone", ancien?.Telephone);
        valider = () => {
            string tel = Obligatoire(telephone);
            if (tel.Count(char.IsDigit) < 6 || tel.Count(char.IsDigit) > 15 ||
                tel.Any(c => !char.IsDigit(c) && !"+ -()".Contains(c)))
                throw new ArgumentException("Vérifiez le numéro de téléphone.");
            var liste = garage.Proprietaires;
            var p = new Proprietaire {
                Id = ancien?.Id ?? liste.Select(x => x.Id).DefaultIfEmpty().Max() + 1,
                Nom = Obligatoire(nom), Prenom = Obligatoire(prenom), Telephone = tel
            };
            if (ancien == null) liste.Add(p);
            else liste[liste.IndexOf(ancien)] = p;
        };
    }
    void Prevoir(Moto moto)
    {
        var choix = Champ("Moto", new ComboBox { ItemsSource = garage.Motos, SelectedItem = moto ?? garage.Motos[0] });
        var operation = Champ("Opération", new ComboBox {
            ItemsSource = new[] { "Vidange", "Freins", "Chaîne", "Pneus", "Filtre à air", "Révision" }, SelectedIndex = 0
        });
        var cible = Texte("Kilométrage prévu au compteur", null);
        var jour = Champ("Date limite (facultatif)", new DatePicker { DisplayDateStart = DateTime.Today });
        var aide = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,12) };
        champs.Children.Add(aide);
        void Actualiser()
        {
            var m = (Moto)choix.SelectedItem;
            var precedent = m.Derniers().FirstOrDefault(e => e.Type == operation.SelectedItem as string);
            cible.Text = Math.Max(m.Compteur,precedent?.Prochain ?? 0).ToString();
            jour.SelectedDate = precedent?.Echeance() >= DateTime.Today ? precedent.Echeance() : null;
            aide.Text = $"Compteur actuel   {m.Compteur:N0} km. " +
                (precedent == null ? "" : "Ce rappel remplacera le précédent. ") +
                "Gardez le kilométrage actuel pour une opération à faire maintenant.";
        }
        choix.SelectionChanged += (s,e) => Actualiser();
        operation.SelectionChanged += (s,e) => Actualiser();
        Actualiser();
        valider = () => {
            MotoChoisie = (Moto)choix.SelectedItem;
            int seuil = Nombre(cible);
            if (seuil < MotoChoisie.Compteur) throw new ArgumentException("Le seuil est inférieur au compteur.");
            Plan = new Entretien { Type = (string)operation.SelectedItem, Km = MotoChoisie.Compteur,
                Prochain = seuil, DatePrevue = jour.SelectedDate };
        };
    }

    void Intervention(Entretien ancien, Moto moto, Entretien rappel)
    {
        var reference = rappel ?? ancien;
        var choix = Champ("Moto", new ComboBox { ItemsSource = garage.Motos,
            SelectedItem = moto ?? garage.Motos[0], IsEnabled = reference == null });
        var type = Champ("Opération", new ComboBox {
            ItemsSource = new[] { "Vidange", "Freins", "Chaîne", "Pneus", "Filtre à air", "Révision" },
            SelectedItem = reference?.Type ?? "Vidange", IsEnabled = rappel == null
        });
        var date = Champ("Date de réalisation", new DatePicker {
            DisplayDateEnd = DateTime.Today, SelectedDate = ancien?.Date ?? DateTime.Today });
        var km = Texte("Relevé (km)", ancien?.Km ?? ((Moto)choix.SelectedItem).Compteur);
        choix.SelectionChanged += (s,e) => km.Text = ((Moto)choix.SelectedItem).Compteur.ToString();
        if (rappel != null)
            champs.Children.Add(new TextBlock { Text = "Indiquez le prochain intervalle ou le kilométrage cible. Le premier seuil atteint déclenche le rappel dans l’application.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,10) });
        var distance = Texte("Intervalle en km à ajouter au relevé", reference == null || moto?.Plans.Contains(reference) == true ? null : reference.Prochain - reference.Km);
        var mois = Texte("Intervalle en mois (facultatif, 1 à 120)", reference?.IntervalleMois);
        var cible = rappel == null ? null : Texte("Prochain entretien au compteur (km)", null);
        bool synchronisation = false;
        var apercu = new TextBlock { Foreground = Foreground, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,12) };
        champs.Children.Add(apercu);
        void Calculer()
        {
            if (cible != null && !synchronisation)
            {
                synchronisation = true;
                cible.Text = int.TryParse(km.Text, out int actuel) && actuel >= 0 &&
                    int.TryParse(distance.Text, out int intervalle) && intervalle > 0
                    ? ((long)actuel + intervalle).ToString() : "";
                synchronisation = false;
            }
            apercu.Text = "Prochaine échéance";
            if (int.TryParse(km.Text, out int k) && int.TryParse(distance.Text, out int d) && d > 0)
                apercu.Text += $"   {(long)k+d:N0} km";
            if (date.SelectedDate.HasValue && int.TryParse(mois.Text, out int n) && n >= 1 && n <= 120)
                apercu.Text += $"   •   {date.SelectedDate.Value.AddMonths(n):dd/MM/yyyy}";
        }
        if (cible != null)
            cible.TextChanged += (s,e) => {
                if (synchronisation) return;
                synchronisation = true;
                distance.Text = int.TryParse(km.Text, out int actuel) && actuel >= 0 &&
                    int.TryParse(cible.Text, out int objectif) && objectif > actuel
                    ? (objectif - actuel).ToString() : "";
                Calculer();
                synchronisation = false;
            };
        km.TextChanged += (s,e) => Calculer();
        distance.TextChanged += (s,e) => Calculer();
        mois.TextChanged += (s,e) => Calculer();
        date.SelectedDateChanged += (s,e) => Calculer();
        Calculer();
        void ReprendreIntervalle()
        {
            if (ancien != null || choix.SelectedItem is not Moto selection || type.SelectedItem is not string operation) return;
            var precedent = selection.DernierEffectue(operation);
            distance.Text = precedent == null ? "" : (precedent.Prochain - precedent.Km).ToString();
            mois.Text = precedent?.IntervalleMois?.ToString() ?? "";
            Calculer();
        }
        choix.SelectionChanged += (s,e) => ReprendreIntervalle();
        type.SelectionChanged += (s,e) => ReprendreIntervalle();
        ReprendreIntervalle();
        var prix = Texte("Coût (DH)", ancien?.Cout ?? 0);
        var categorie = Champ("Catégorie", new ComboBox {
            ItemsSource = new[] { "Entretien courant", "Réparation", "Contrôle", "Remplacement" },
            SelectedItem = reference?.Categorie ?? "Entretien courant"
        });
        var pieces = Texte("Pièces utilisées", ancien?.Pieces);
        var atelier = Texte("Garage", ancien?.Garage);
        var technicien = Texte("Mécanicien", ancien?.Mecanicien);
        var notes = Texte("Notes", ancien?.Notes);
        notes.MaxLength = 1000;
        notes.TextWrapping = TextWrapping.Wrap;
        notes.MinHeight = 60;
        valider = () => {
            if (!decimal.TryParse(prix.Text.Replace('.', ','), out decimal cout) ||
                cout < 0 || cout > 999999999 || decimal.Round(cout, 2) != cout)
                throw new ArgumentException("Coût attendu entre 0 et 999999999 DH avec deux décimales maximum.");
            if (date.SelectedDate == null || type.SelectedItem == null)
                throw new ArgumentException("Choisissez une date et une opération.");
            var m = (Moto)choix.SelectedItem;
            int? duree = mois.Text.Trim() == "" ? null : Nombre(mois);
            if (cible != null && Nombre(cible) <= Nombre(km)) throw new ArgumentException("La prochaine échéance doit dépasser le compteur actuel.");
            long prochain = (long)Nombre(km) + Nombre(distance);
            if (prochain <= Nombre(km)) throw new ArgumentException("L’intervalle doit être supérieur à zéro.");
            if (duree < 1 || duree > 120 || prochain > int.MaxValue)
                throw new ArgumentException("Vérifiez les intervalles en km et en mois.");
            if (rappel != null && (date.SelectedDate.Value < rappel.Date || Nombre(km) < m.Compteur))
                throw new ArgumentException("La date doit suivre le dernier entretien et le relevé doit atteindre le compteur actuel.");
            if (ancien != null && Nombre(km) > m.Compteur)
                throw new ArgumentException("Mettez d’abord à jour le compteur de la moto.");
            MotoChoisie = m;
            m.Enregistrer(new Entretien {
                IntervalleMois = duree, Categorie = (string)categorie.SelectedItem,
                Pieces = pieces.Text, Garage = atelier.Text, Mecanicien = technicien.Text, Notes = notes.Text,
                Date = date.SelectedDate.Value, Type = type.SelectedItem.ToString(),
                Km = Nombre(km), Prochain = (int)prochain, Cout = cout
            }, ancien);
        };
    }
}

