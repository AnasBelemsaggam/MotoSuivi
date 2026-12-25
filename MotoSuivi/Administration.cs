using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace MotoSuivi;

public sealed partial class GarageSqlite
{
    static void VerifierSession(SqliteCommand cmd,Session s)
    {
        if(s==null) throw new UnauthorizedAccessException();
        cmd.CommandText="SELECT COUNT(*) FROM Comptes WHERE Identifiant=$login AND Administrateur=$role AND Actif=1";
        cmd.Parameters.AddWithValue("$login",s.Identifiant);
        cmd.Parameters.AddWithValue("$role",s.Admin?1:0);
        bool actif=Convert.ToInt32(cmd.ExecuteScalar())==1;
        cmd.Parameters.Clear();
        if(!actif) throw new UnauthorizedAccessException("Compte indisponible. Reconnectez-vous.");
    }
}

public record AccesUtilisateur(string Email,bool Actif);

public partial class Comptes
{
    public Dictionary<int,AccesUtilisateur> Utilisateurs(Session admin)
    {
        if(admin?.Admin!=true)throw new UnauthorizedAccessException();
        using var db=Ouvrir();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT ProprietaireId, Identifiant, Actif FROM Comptes WHERE Administrateur=0 AND ProprietaireId IS NOT NULL";
        using var r=cmd.ExecuteReader();
        var resultat=new Dictionary<int,AccesUtilisateur>();
        while(r.Read())resultat.Add(r.GetInt32(0),new AccesUtilisateur(r.GetString(1),r.GetBoolean(2)));
        return resultat;
    }

    // Le compte administrateur ne peut pas être désactivé ou réinitialisé ici.
    public void Gerer(Session admin,string email,bool actif,string motDePasse=null)
    {
        if(admin?.Admin!=true)throw new UnauthorizedAccessException();
        using var db=Ouvrir();
        using var transaction=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=transaction;
        string condition = " WHERE Identifiant=$email AND Administrateur=0 AND EXISTS(SELECT 1 FROM Comptes WHERE Identifiant=$admin AND Administrateur=1 AND Actif=1)";
        cmd.Parameters.AddWithValue("$email",email);
        cmd.Parameters.AddWithValue("$admin",admin.Identifiant);
        if(motDePasse==null)
        {
            cmd.CommandText="UPDATE Comptes SET Actif=$actif"+condition;
            cmd.Parameters.AddWithValue("$actif",actif?1:0);
        }
        else
        {
            if(motDePasse.Length!=10 || string.IsNullOrWhiteSpace(motDePasse))
                throw new ArgumentException("Le mot de passe doit contenir exactement 10 caractères.");
            var sel=RandomNumberGenerator.GetBytes(16);
            cmd.CommandText="UPDATE Comptes SET Empreinte=$hash, Sel=$sel, Iterations=$tours"+condition;
            cmd.Parameters.AddWithValue("$sel",sel);
            cmd.Parameters.AddWithValue("$hash",Empreinte(motDePasse,sel,Iterations));
            cmd.Parameters.AddWithValue("$tours",Iterations);
        }
        if(cmd.ExecuteNonQuery()!=1)throw new UnauthorizedAccessException("Compte indisponible.");
        transaction.Commit();
    }
}
