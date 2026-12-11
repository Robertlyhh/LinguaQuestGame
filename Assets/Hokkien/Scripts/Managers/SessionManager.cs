using UnityEngine;
using System.Linq;
using System.Collections.Generic;

using NUnit.Framework;
using DG.Tweening;
public class SessionManager : MonoBehaviour   
{
    private static bool suppressSaveOnQuit;

    // TODO - Implement ISessionData interface into classes 
    // with the load and save functions
    [Header("File Storage Config")]
    [SerializeField] private string fileName;

    private GameData gameData;
    public GameData GameData => gameData;
    private List<ISessionData> sessionDataObjects = new List<ISessionData>();
    private FileDataHandler fileDataHandler;
    private bool gameDataLoaded;

    public static SessionManager Instance { get; private set; }

    public void Awake()
    {
        suppressSaveOnQuit = false;

        if (Instance != null)
        {
            Debug.LogError("Found more than one instance" +
                " of Game Data Manager in the scene.");
        }
        Instance = this;

        // Initialize the file handler early so SaveGame is safe even if Start
        // did not run before application quit.
        this.fileDataHandler ??= new FileDataHandler(
            Application.persistentDataPath, fileName
        );
        this.sessionDataObjects = FindAllSessionDataObjects();
    }

    public void Start()
    {
        LoadGame();
    }

    public void NewGame()
    {
        this.gameData = new GameData();
    }

    public void LoadGame()
    {
        gameDataLoaded = false;
        this.gameData = this.fileDataHandler.Load();
        if (this.gameData == null)
        {
            Debug.Log("No data was found. Initializing new game data.");
            NewGame();
        }

        // The backpack is stored on the server under playerId. The id used to be
        // created only when the game saved on quit, so a new game (also one started
        // from the ending screen) fell back to the shared "player_001" and showed
        // items collected by everyone before. Create it now and save it so the
        // later scenes of this game reuse the same id.
        if (string.IsNullOrEmpty(this.gameData.playerId))
        {
            this.gameData.playerId = System.Guid.NewGuid().ToString();
            this.fileDataHandler.Save(this.gameData);
        }

        foreach(ISessionData sessionDataObject in this.sessionDataObjects)
        {
            sessionDataObject.LoadData(this.gameData);
        }

        gameDataLoaded = true;
    }

    public void SaveGame()
    {
        // Domain reloads can clear runtime-only fields before Unity quits.
        if (!gameDataLoaded || this.gameData == null)
        {
            Debug.LogWarning("[SessionManager] Skipping save because game data was not loaded.");
            return;
        }

        this.fileDataHandler ??= new FileDataHandler(
            Application.persistentDataPath, fileName
        );
        this.sessionDataObjects ??= FindAllSessionDataObjects();

        foreach (ISessionData sessionDataObject in this.sessionDataObjects)
        {
            sessionDataObject.SaveData(ref this.gameData);
        }
        this.fileDataHandler.Save(this.gameData);
    }

    public void OnApplicationQuit()
    {
        if (!suppressSaveOnQuit)
        {
            SaveGame();
        }
    }

    public static void PreventSavingDeletedProgress()
    {
        suppressSaveOnQuit = true;

        if (Instance != null)
        {
            Instance.gameDataLoaded = false;
            Instance.gameData = null;
        }
    }

    private List<ISessionData> FindAllSessionDataObjects()
    {
        // Enumerates over all objects that implement that 
        // ISessionData interface and puts them into a list
        IEnumerable<ISessionData> sessionDataObjects = 
            FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None
                ).OfType<ISessionData>();

        return new List<ISessionData>(sessionDataObjects);
    }
}
