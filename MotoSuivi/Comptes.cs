using Microsoft.Data.Sqlite;
using System;
using System.Security.Cryptography;

namespace MotoSuivi;

public record Session(string Identifiant, bool Admin, string NomComplet = null);

public partial class Comptes
{
    readonly string connexion;
    const int Iterations = 600000;
    public Comptes(string chemin)
    {
        connexion = new SqliteConnectionStringBuilder { DataSource = chemin }.ToString();
        using var db = Ouvrir();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Comptes(
                Identifiant TEXT PRIMARY KEY, Administrateur INTEGER NOT NULL,
                Sel BLOB NOT NULL, Empreinte BLOB NOT NULL, Iterations INTEGER NOT NULL, NomComplet TEXT)
            """;
        cmd.ExecuteNonQuery();
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Comptes') WHERE name='NomComplet'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE Comptes ADD COLUMN NomComplet TEXT";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Comptes') WHERE name='ProprietaireId'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE Comptes ADD COLUMN ProprietaireId INTEGER";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Preferences(Login TEXT PRIMARY KEY, Avatar BLOB, Lectures TEXT);
            """;
        cmd.ExecuteNonQuery();
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Comptes') WHERE name='Actif'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE Comptes ADD COLUMN Actif INTEGER NOT NULL DEFAULT 1";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS CompteUnique ON Comptes(ProprietaireId)";
        cmd.ExecuteNonQuery();
    }

    SqliteConnection Ouvrir()
    {
        var db = new SqliteConnection(connexion);
        db.Open();
        return db;
    }

    public bool PremierDemarrage()
    {
        using var db = Ouvrir();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Comptes";
        return Convert.ToInt32(cmd.ExecuteScalar()) == 0;
    }

    static byte[] Empreinte(string secret, byte[] sel, int tours) =>
        Rfc2898DeriveBytes.Pbkdf2(secret, sel, tours, HashAlgorithmName.SHA256, 32);

    public Session Creer(string nom, string secret, Session auteur, int? proprietaire = null)
    {
        nom = nom.Trim().ToLowerInvariant();
        if (nom.Length < 3 || nom.Length > 40)
            throw new ArgumentException("Choisissez un identifiant de 3 à 40 caractères.");
        if (secret.Length != 10 || string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Utilisez exactement 10 caractères pour le mot de passe.");
        bool premier = auteur == null;
        if (!premier && !auteur.Admin) throw new UnauthorizedAccessException();
        byte[] sel = RandomNumberGenerator.GetBytes(16);
        using var db = Ouvrir();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO Comptes(Identifiant,Administrateur,Sel,Empreinte,Iterations,ProprietaireId)
            SELECT $nom,$admin,$sel,$empreinte,$tours,$proprio
            WHERE ($admin=1 AND NOT EXISTS(SELECT 1 FROM Comptes))
            OR ($admin=0 AND $proprio IS NOT NULL AND EXISTS(SELECT 1 FROM Comptes WHERE Identifiant=$auteur AND Administrateur=1))
            """;
        cmd.Parameters.AddWithValue("$nom",nom);
        cmd.Parameters.AddWithValue("$proprio",(object)proprietaire ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$admin",premier ? 1 : 0);
        cmd.Parameters.AddWithValue("$auteur",auteur?.Identifiant ?? "");
        cmd.Parameters.AddWithValue("$sel",sel);
        cmd.Parameters.AddWithValue("$empreinte",Empreinte(secret,sel,Iterations));
        cmd.Parameters.AddWithValue("$tours",Iterations);
        if (cmd.ExecuteNonQuery() != 1)
            throw new ArgumentException(premier ? "Un administrateur existe déjà. Relancez l’application." : "Identifiant ou propriétaire déjà associé. Sélectionnez un propriétaire avec au moins une moto.");
        return new Session(nom,premier);
    }

    public Session Inscrire(string identifiant, string secret, string prenom, string nom, string telephone = null)
    {
        identifiant = identifiant.Trim().ToLowerInvariant();
        prenom = prenom.Trim();
        if (telephone != null)
        {
            telephone = telephone.Trim().Replace(" ", "").Replace("-", "");
            if (!System.Text.RegularExpressions.Regex.IsMatch(telephone, @"\A\+?[0-9]{8,15}\z"))
                throw new ArgumentException("Indiquez un téléphone valide de 8 à 15 chiffres.");
        }
        nom = nom.Trim();
        if (prenom.Length == 0 || nom.Length == 0)
            throw new ArgumentException("Indiquez votre prénom et votre nom.");
        if (identifiant.Length > 40 || !System.Net.Mail.MailAddress.TryCreate(identifiant, out var adresse)
            || adresse.Address != identifiant || !adresse.Host.Contains('.'))
            throw new ArgumentException("Entrez une adresse e-mail valide.");
        if (secret.Length != 10 || string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Utilisez exactement 10 caractères.");
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT COUNT(*) FROM Comptes WHERE Administrateur=1";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) throw new UnauthorizedAccessException();
        cmd.CommandText = "PRAGMA user_version";
        int version = Convert.ToInt32(cmd.ExecuteScalar());
        // Chaque inscription crée son propre propriétaire sans accès aux motos existantes.
        cmd.CommandText = "INSERT INTO Proprietaires(Prenom,Nom,Telephone) VALUES($prenom,$nom,$tel) RETURNING Id";
        cmd.Parameters.AddWithValue("$tel",telephone ?? "Non renseigné");
        cmd.Parameters.AddWithValue("$prenom",prenom);
        cmd.Parameters.AddWithValue("$nom",nom);
        long id = Convert.ToInt64(cmd.ExecuteScalar());
        byte[] sel = RandomNumberGenerator.GetBytes(16);
        cmd.CommandText = """
            INSERT OR IGNORE INTO Comptes(Identifiant,Administrateur,Sel,Empreinte,Iterations,NomComplet,ProprietaireId)
            VALUES($mail,0,$sel,$hash,$tours,$complet,$id)
            """;
        cmd.Parameters.AddWithValue("$mail",identifiant);
        cmd.Parameters.AddWithValue("$sel",sel);
        cmd.Parameters.AddWithValue("$hash",Empreinte(secret,sel,Iterations));
        cmd.Parameters.AddWithValue("$tours",Iterations);
        cmd.Parameters.AddWithValue("$complet",prenom+" "+nom);
        cmd.Parameters.AddWithValue("$id",id);
        if (cmd.ExecuteNonQuery()!=1) throw new ArgumentException("Cette adresse est déjà utilisée.");
        cmd.CommandText = "PRAGMA user_version="+(version+1);
        cmd.ExecuteNonQuery();
        transaction.Commit();
        return new Session(identifiant,false,prenom+" "+nom);
    }

    public Session Connecter(string nom, string secret)
    {
        using var db = Ouvrir();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Administrateur,Sel,Empreinte,Iterations,NomComplet FROM Comptes WHERE Identifiant=$nom AND Actif=1";
        cmd.Parameters.AddWithValue("$nom",nom.Trim().ToLowerInvariant());
        using var r = cmd.ExecuteReader();
        bool connu = r.Read();
        var calcul = Empreinte(secret,connu ? (byte[])r[1] : new byte[16],connu ? r.GetInt32(3) : Iterations);
        if (!connu || !CryptographicOperations.FixedTimeEquals(calcul,(byte[])r[2]))
            throw new ArgumentException("Identifiant ou mot de passe incorrect.");
        return new Session(nom.Trim().ToLowerInvariant(),r.GetBoolean(0),r[4] as string);
    }
}
