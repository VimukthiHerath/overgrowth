using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The game loop: an objective, a win at the reactor, a lose screen when the player dies, a pause menu, and restart.
// Added to the scene automatically when it contains Markers/Spawns/ReactorGoal, so it needs no scene edits.
public sealed class GameFlow : MonoBehaviour
{
    public enum State { Title, Playing, Won, Lost, Paused }

    [SerializeField, Min(0.5f)] float winRadius = 3f;
    [SerializeField, Min(0.5f)] float winHeight = 3f;

    public static GameFlow Instance { get; private set; }
    // Spawn protection: nothing shoots, bites or locks on for the first seconds, so the player can look around.
    public const float GraceSeconds = 15f;
    public static bool EnemiesMayAttack => Instance == null || Instance.Elapsed >= GraceSeconds;
    public State Current { get; private set; } = State.Playing;
    // After a restart the player has already seen the title, so go straight back into the game.
    static bool skipTitleOnce;
    [SerializeField] bool showTitle = true;
    public int Deaths { get; private set; }
    public int Kills { get; private set; }
    public float Elapsed { get; private set; }

    Transform player;
    Health playerHealth;
    Transform goal;
    float nextKillScan;
    GUIStyle title, body, hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (GameObject.Find("Markers/Spawns/ReactorGoal") == null) return;
        if (Object.FindAnyObjectByType<GameFlow>() != null) return;
        new GameObject("GameFlow").AddComponent<GameFlow>();
    }

    void Start()
    {
        Instance = this;
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerHealth = movement.GetComponent<Health>();
        }
        goal = GameObject.Find("Markers/Spawns/ReactorGoal")?.transform;
        if (playerHealth != null) playerHealth.Died += OnPlayerDied;
        Time.timeScale = 1f;
        MakeBeacon();
        if (showTitle && !skipTitleOnce) SetState(State.Title);
        skipTitleOnce = false;
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        Time.timeScale = 1f;
    }

    // A green light at the goal so the player can find it.
    void MakeBeacon()
    {
        if (goal == null) return;
        var go = new GameObject("ReactorBeacon");
        go.transform.position = goal.position + Vector3.up * 1.5f;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.3f, 1f, 0.6f);
        light.intensity = 6f;
        light.range = 12f;
        light.shadows = LightShadows.None;
    }

    void OnPlayerDied()
    {
        if (Current != State.Playing) return;
        Deaths++;
        SetState(State.Lost);
    }

    void Update()
    {
        if (Current == State.Title)
        {
            if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
                BeginGame();
        }
        else if (Current == State.Playing || Current == State.Paused)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetState(Current == State.Paused ? State.Playing : State.Paused);
        }
        else if (Keyboard.current != null && (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
        {
            Restart();
        }

        if (Current == State.Playing) Tick();
    }

    // The per-frame rules, public so tests can run them without stepping frames.
    public void Tick()
    {
        if (Current != State.Playing || player == null) return;
        Elapsed += Time.deltaTime;

        if (Time.unscaledTime >= nextKillScan)
        {
            nextKillScan = Time.unscaledTime + 1f;
            int dead = 0;
            foreach (AgentDeath d in Object.FindObjectsByType<AgentDeath>(FindObjectsInactive.Include))
                if (d.IsDead) dead++;
            Kills = Mathf.Max(Kills, dead);
        }

        if (goal != null)
        {
            Vector3 d = player.position - goal.position;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat <= winRadius && Mathf.Abs(d.y) <= winHeight) SetState(State.Won);
        }
    }

    void SetState(State next)
    {
        Current = next;
        bool frozen = next != State.Playing;
        Time.timeScale = frozen ? 0f : 1f;
        Cursor.lockState = frozen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = frozen;
    }

    void BeginGame()
    {
        GameAudio.Play2D("start", 1f, 1f, true);
        SetState(State.Playing);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        skipTitleOnce = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
            ? SceneManager.GetActiveScene().buildIndex
            : 0);
    }

    // For tests: go back to playing without reloading the scene.
    public void ResetForTest()
    {
        Deaths = 0; Kills = 0; Elapsed = 0f;
        SetState(State.Playing);
    }

    void OnGUI()
    {
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            body = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            hint = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        }

        if (Current == State.Playing)
        {
            DrawObjective();
            return;
        }
        if (Current == State.Title)
        {
            DrawTitle();
            return;
        }

        Color old = GUI.color;
        Color tint = Current == State.Won ? new Color(0f, 0.25f, 0.1f, 0.8f)
                   : Current == State.Lost ? new Color(0.3f, 0f, 0f, 0.85f)
                   : new Color(0f, 0f, 0f, 0.7f);
        GUI.color = tint;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        string head = Current == State.Won ? "REACTOR SECURED" : Current == State.Lost ? "YOU DIED" : "PAUSED";
        GUI.Label(new Rect(cx - 400, cy - 150, 800, 80), head, title);
        if (Current != State.Paused)
            GUI.Label(new Rect(cx - 400, cy - 70, 800, 40),
                $"Time {Mathf.FloorToInt(Elapsed / 60f):00}:{Mathf.FloorToInt(Elapsed % 60f):00}    Enemies down {Kills}    Deaths {Deaths}", body);

        if (Current == State.Paused && GUI.Button(new Rect(cx - 110, cy - 20, 220, 40), "Resume  (Esc)"))
        {
            GameAudio.Play2D("click", 1f, 1f, true);
            SetState(State.Playing);
        }
        if (GUI.Button(new Rect(cx - 110, cy + (Current == State.Paused ? 30 : -10), 220, 40), "Restart  (R)"))
        {
            GameAudio.Play2D("click", 1f, 1f, true);
            Restart();
        }
        if (GUI.Button(new Rect(cx - 110, cy + (Current == State.Paused ? 80 : 40), 220, 40), "Quit"))
        {
            GameAudio.Play2D("click", 1f, 1f, true);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        GUI.color = old;
    }

    void DrawTitle()
    {
        Color old = GUI.color;
        GUI.color = new Color(0f, 0.02f, 0.02f, 0.93f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = new Color(0.3f, 1f, 0.65f);
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        GUI.Label(new Rect(cx - 450, cy - 230, 900, 90), "OVERGROWTH", title);
        GUI.color = new Color(0.8f, 0.9f, 0.85f);
        GUI.Label(new Rect(cx - 450, cy - 150, 900, 40), "The facility is overrun. Reach the reactor and shut it down.", body);

        GUI.color = new Color(0.85f, 0.85f, 0.85f);
        var left = new GUIStyle(hint) { alignment = TextAnchor.UpperLeft };
        GUI.Label(new Rect(cx - 250, cy - 90, 520, 220),
            "WASD  move              Mouse  look\n" +
            "Left click  fire        Right click  aim\n" +
            "R  reload               1-4  weapons,  5  grenade / smoke\n" +
            "Scroll  cycle gear      E  open doors and supply crates\n" +
            "Space  jump             Esc  pause        M  mute", left);

        GUI.color = new Color(1f, 0.85f, 0.4f);
        GUI.Label(new Rect(cx - 450, cy + 80, 900, 30), "Guards shoot. Drones lock on. Dogs follow your scent, and water breaks the trail.", hint);
        GUI.color = Color.white;
        if (GUI.Button(new Rect(cx - 120, cy + 125, 240, 46), "START  (Enter)"))
            BeginGame();
        GUI.color = old;
    }

    void DrawObjective()
    {
        if (goal == null || player == null) return;
        float distance = Vector3.Distance(player.position, goal.position);
        GUI.Label(new Rect(Screen.width / 2f - 300, 12, 600, 28), $"Objective: reach the reactor  ({distance:F0} m)", hint);
    }
}
