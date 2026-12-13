using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// Everything the game remembers between sessions.
[Serializable]
public class SaveData
{
    public List<string> inventory = new List<string>();
    public bool level2Unlocked = false;
    public bool level1Complete = false;
    public bool level2Complete = false;
    public bool gameComplete = false;
    public bool musicOn = true;

    // Settings (0..1 volumes; sensitivity is a multiplier)
    public float masterVolume = 1f;
    public float musicVolume = 0.7f;
    public float sfxVolume = 1f;
    public float ambientVolume = 1f;
    public float mouseSensitivity = 1f;
}

// Saves SaveData as JSON, encrypted with AES so the file can't be
// casually opened and edited in a text editor. A SHA-256 checksum of
// the JSON is stored with it; if the file was tampered with, the
// checksum won't match and the save falls back to factory defaults.
public static class SaveSystem
{
    const string FileName = "escape_save.dat";

    // 32-byte key and 16-byte IV (AES-256). Hard-coded keys are fine for a
    // class project: the goal is to stop casual edits, not a determined hacker.
    static readonly byte[] Key = Encoding.UTF8.GetBytes("CSCI204-EscapeRoom-Final-Key-32b");
    static readonly byte[] IV = Encoding.UTF8.GetBytes("EscapeRoomIV2026");

    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    [Serializable]
    class Envelope
    {
        public string json;
        public string checksum;
    }

    public static void Save(SaveData data)
    {
        try
        {
            string json = JsonUtility.ToJson(data);
            Envelope env = new Envelope { json = json, checksum = Hash(json) };
            byte[] encrypted = Encrypt(JsonUtility.ToJson(env));
            File.WriteAllBytes(SavePath, encrypted);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Save failed: " + e.Message);
        }
    }

    public static SaveData Load()
    {
        if (!File.Exists(SavePath))
            return new SaveData();

        try
        {
            string envJson = Decrypt(File.ReadAllBytes(SavePath));
            Envelope env = JsonUtility.FromJson<Envelope>(envJson);

            if (env == null || env.checksum != Hash(env.json))
            {
                Debug.LogWarning("[SaveSystem] Save file failed its checksum; using defaults.");
                return new SaveData();
            }

            return JsonUtility.FromJson<SaveData>(env.json) ?? new SaveData();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Save file unreadable (" + e.Message + "); using defaults.");
            return new SaveData();
        }
    }

    public static void Delete()
    {
        if (File.Exists(SavePath))
            File.Delete(SavePath);
    }

    static byte[] Encrypt(string plain)
    {
        using Aes aes = Aes.Create();
        aes.Key = Key;
        aes.IV = IV;
        using ICryptoTransform enc = aes.CreateEncryptor();
        byte[] bytes = Encoding.UTF8.GetBytes(plain);
        return enc.TransformFinalBlock(bytes, 0, bytes.Length);
    }

    static string Decrypt(byte[] cipher)
    {
        using Aes aes = Aes.Create();
        aes.Key = Key;
        aes.IV = IV;
        using ICryptoTransform dec = aes.CreateDecryptor();
        return Encoding.UTF8.GetString(dec.TransformFinalBlock(cipher, 0, cipher.Length));
    }

    static string Hash(string s)
    {
        using SHA256 sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s + "|salt-204")));
    }
}
