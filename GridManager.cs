using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;


public struct Move
{
    public int row;
    public int col;
    public int previousValue;
}

public class GridManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject cellPrefab;
    public Transform gridContainer;

    [Header("Top Bar UI")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI errorText;

    
    [Header("Pause UI")]
    public GameObject pauseMenuPanel;

    [Header("Game Settings")]
    public Difficulty currentDifficulty = Difficulty.Normal;

    public enum Difficulty { Easy, Normal, Hard, Expert }


    [Header("PvP UI Settings")]
    public GameObject hintButton;
    public GameObject pauseButton;
    public GameObject surrenderButton;
    public GameObject surrenderConfirmPanel;
    public GameObject pvpResultPanel;
    public TextMeshProUGUI pvpResultTitle;
    public TextMeshProUGUI pvpResultReason;


    [Header("PvE UI Settings")]
    public GameObject pveResultPanel;
    public TextMeshProUGUI pveResultTitle;
    public TextMeshProUGUI pveResultTimeText;

    [Header("Audio & VFX")]
    public AudioSource bgmSource; 
    public AudioSource sfxSource; 
    public AudioClip clickClip;
    public AudioClip errorClip;
    public AudioClip winClip;
    public AudioClip loseClip;


    
    private DatabaseReference dbRef;
    private string myUid;
    private string pvpRoomId;
    private string pvpDiff;
    private bool isHost;

    private int[,] solutionBoard = new int[9, 9];
    private int[,] puzzleBoard = new int[9, 9];
    private int[,] playerBoard = new int[9, 9];

    private List<GameObject> uiCells = new List<GameObject>();
    private int selectedCellIndex = -1;
    private Stack<Move> moveHistory = new Stack<Move>();

    private float elapsedTime = 0f;
    private bool isTimerRunning = false;
    private bool isGameOver = false;

    
    private bool isPaused = false;

    private int currentErrors = 0;
    private int maxErrors = 3;

    void Start()
    {
        CreateEmptyGrid();
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        myUid = FirebaseAuth.DefaultInstance.CurrentUser.UserId;


        if (PlayerPrefs.GetInt("IsPvP", 0) == 1)
        {
            StartPvPMode();
        }
        else
        {
            
            if (PlayerPrefs.GetInt("IsLoadingSave", 0) == 1)
            {
                
                LoadGameFromFirebase();
            }
            else
            {
                
                if (PlayerPrefs.HasKey("SelectedDifficulty"))
                {
                    currentDifficulty = (Difficulty)PlayerPrefs.GetInt("SelectedDifficulty");
                }
                GenerateSudoku();
                CreatePuzzle(currentDifficulty);
                SetupGameRules();
                UpdateUI();

                elapsedTime = 0f;
                isTimerRunning = true;
                isGameOver = false;
                isPaused = false;
            }

            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        }

    }

    
    void LoadGameFromFirebase()
    {
        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        if (auth.CurrentUser == null) return;

        string uid = auth.CurrentUser.UserId;
        DatabaseReference dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        Debug.Log("Đang tải dữ liệu từ Cloud...");

        dbRef.Child("users").Child(uid).Child("savedGame").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                
                string json = task.Result.GetRawJsonValue();

                
                SaveData data = JsonUtility.FromJson<SaveData>(json);

                
                elapsedTime = data.time;
                currentErrors = data.errors;
                currentDifficulty = (Difficulty)data.difficulty;

                
                maxErrors = (currentDifficulty == Difficulty.Easy) ? 999 :
                            (currentDifficulty == Difficulty.Normal ? 5 :
                            (currentDifficulty == Difficulty.Hard ? 3 : 1));
                UpdateErrorUI();

                
                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 9; c++)
                    {
                        int index = r * 9 + c;
                        playerBoard[r, c] = data.playerBoard1D[index];
                        puzzleBoard[r, c] = data.puzzleBoard1D[index];
                        solutionBoard[r, c] = data.solutionBoard1D[index];
                    }
                }

                
                UpdateUI();
                isTimerRunning = true;
                isGameOver = false;
                isPaused = false;

                Debug.Log("Tải game cũ thành công!");
            }
            else
            {
                Debug.LogError("Không tìm thấy dữ liệu trên Cloud!");
            }
        });
    }

    void Update()
    {
        
        if (isTimerRunning && !isGameOver && !isPaused)
        {
            elapsedTime += Time.deltaTime;
            UpdateTimerUI();
        }
    }

    
    
    

    public void PauseGame()
    {
        if (isGameOver) return; 

        isPaused = true;
        pauseMenuPanel.SetActive(true); 
    }

    public void ResumeGame()
    {
        isPaused = false;
        pauseMenuPanel.SetActive(false); 
    }

    public void SaveAndQuit()
    {
        
        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        if (auth.CurrentUser == null)
        {
            Debug.LogError("Chưa đăng nhập! Không biết lưu cho ai.");
            return;
        }

        
        string uid = auth.CurrentUser.UserId;

        
        DatabaseReference dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        
        SaveData data = new SaveData();
        data.time = elapsedTime;
        data.errors = currentErrors;
        data.difficulty = (int)currentDifficulty;

        
        for (int r = 0; r < 9; r++)
        {
            for (int c = 0; c < 9; c++)
            {
                int index = r * 9 + c;
                data.playerBoard1D[index] = playerBoard[r, c];
                data.puzzleBoard1D[index] = puzzleBoard[r, c];
                data.solutionBoard1D[index] = solutionBoard[r, c];
            }
        }

        
        string json = JsonUtility.ToJson(data);
        Debug.Log("Đang tải dữ liệu lên Cloud");

        
        dbRef.Child("users").Child(uid).Child("savedGame").SetRawJsonValueAsync(json).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogError("Lưu thất bại: " + task.Exception);
                return;
            }

            Debug.Log("Đã lưu ván đấu lên Firebase");

            
            Time.timeScale = 1f;

            
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        });
    }

    

    void UpdateTimerUI()
    {
        int minutes = Mathf.FloorToInt(elapsedTime / 60F);
        int seconds = Mathf.FloorToInt(elapsedTime - minutes * 60);
        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }

    void SetupGameRules()
    {
        currentErrors = 0;
        switch (currentDifficulty)
        {
            case Difficulty.Easy: maxErrors = 999; break;
            case Difficulty.Normal: maxErrors = 5; break;
            case Difficulty.Hard: maxErrors = 3; break;
            case Difficulty.Expert: maxErrors = 1; break;
        }
        UpdateErrorUI();
    }

    void UpdateErrorUI()
    {
        if (currentDifficulty == Difficulty.Easy) errorText.text = "Lỗi: " + currentErrors;
        else errorText.text = "Lỗi: " + currentErrors + "/" + maxErrors;
    }

    void CreateEmptyGrid()
    {
        for (int i = 0; i < 81; i++)
        {
            GameObject newCell = Instantiate(cellPrefab, gridContainer);
            newCell.name = "Cell_" + i;
            TextMeshProUGUI cellText = newCell.GetComponentInChildren<TextMeshProUGUI>();
            if (cellText != null) cellText.text = "";

            int index = i;
            newCell.GetComponent<Button>().onClick.AddListener(() => OnCellSelected(index));
            uiCells.Add(newCell);
        }
    }

    public void OnCellSelected(int index)
    {
        
        if (isGameOver || isPaused) return;

        selectedCellIndex = index;
        foreach (GameObject cell in uiCells)
        {
            if (cell.GetComponent<Image>().color == Color.yellow)
                cell.GetComponent<Image>().color = Color.white;
        }
        uiCells[selectedCellIndex].GetComponent<Image>().color = Color.yellow;
    }

    public void OnNumberInput(int number)
    {
        
        if (isGameOver || isPaused || selectedCellIndex == -1) return;

        int row = selectedCellIndex / 9;
        int col = selectedCellIndex % 9;

        if (puzzleBoard[row, col] != 0) return;

        moveHistory.Push(new Move { row = row, col = col, previousValue = playerBoard[row, col] });

        playerBoard[row, col] = number;
        
        bool isCorrect = IsValidPlayerMove(row, col, number);

        TextMeshProUGUI textUI = uiCells[selectedCellIndex].GetComponentInChildren<TextMeshProUGUI>();
        textUI.text = number.ToString();

        if (isCorrect)
        {
            textUI.color = Color.blue;
            PlaySFX(clickClip);
        }
        else
        {
            textUI.color = Color.red;
            currentErrors++;
            UpdateErrorUI();
            PlaySFX(errorClip);

            if (currentErrors >= maxErrors && currentDifficulty != Difficulty.Easy)
            {
                
                if (PlayerPrefs.GetInt("IsPvP", 0) == 1)
                {
                    
                    DeclareMatchResult("surrender");
                }
                else
                {
                    
                    GameOverPvE(false);
                }
                return;
            }
        }
        CheckWinCondition();
    }

    public void OnEraseInput()
    {
        if (isGameOver || isPaused || selectedCellIndex == -1) return;
        int row = selectedCellIndex / 9;
        int col = selectedCellIndex % 9;

        if (puzzleBoard[row, col] == 0)
        {
            moveHistory.Push(new Move { row = row, col = col, previousValue = playerBoard[row, col] });
            playerBoard[row, col] = 0;
            uiCells[selectedCellIndex].GetComponentInChildren<TextMeshProUGUI>().text = "";
            UpdateUI();
            PlaySFX(clickClip);
        }
    }

    public void UndoMove()
    {
        if (isGameOver || isPaused) return;
        if (moveHistory.Count > 0)
        {
            Move lastMove = moveHistory.Pop();
            playerBoard[lastMove.row, lastMove.col] = lastMove.previousValue;
            int cellIndex = lastMove.row * 9 + lastMove.col;
            TextMeshProUGUI textUI = uiCells[cellIndex].GetComponentInChildren<TextMeshProUGUI>();

            if (lastMove.previousValue == 0) textUI.text = "";
            else
            {
                textUI.text = lastMove.previousValue.ToString();
                
                bool isCorrect = IsValidPlayerMove(lastMove.row, lastMove.col, lastMove.previousValue);
                textUI.color = isCorrect ? Color.blue : Color.red;
            }
            UpdateUI();
            PlaySFX(clickClip);
        }
    }

    public void UseHint()
    {
        if (isGameOver || isPaused || selectedCellIndex == -1) return;
        int row = selectedCellIndex / 9;
        int col = selectedCellIndex % 9;

        if (puzzleBoard[row, col] != 0) return;

        moveHistory.Push(new Move { row = row, col = col, previousValue = playerBoard[row, col] });
        int correctValue = solutionBoard[row, col];
        playerBoard[row, col] = correctValue;

        TextMeshProUGUI textUI = uiCells[selectedCellIndex].GetComponentInChildren<TextMeshProUGUI>();
        textUI.text = correctValue.ToString();
        textUI.color = new Color(0, 0.5f, 0);

        CheckWinCondition();
        PlaySFX(clickClip);
    }

    void TriggerGameOver()
    {
        isGameOver = true;
        isTimerRunning = false;
        Debug.Log("💀 GAME OVER! BẠN ĐÃ MẮC QUÁ NHIỀU LỖI!");
        foreach (GameObject cell in uiCells)
        {
            cell.GetComponent<Image>().color = new Color(1f, 0.8f, 0.8f);
        }
    }

    void CheckWinCondition()
    {
        for (int r = 0; r < 9; r++)
        {
            for (int c = 0; c < 9; c++)
            {
                if (playerBoard[r, c] != solutionBoard[r, c]) return;
            }
        }

        
        if (PlayerPrefs.GetInt("IsPvP", 0) == 1)
        {
            DeclareMatchResult("finish"); 
        }
        else
        {
            GameOverPvE(true); 
        }
    }

    
    void SaveRecordToFirebase()
    {
        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        if (auth.CurrentUser == null) return;

        string uid = auth.CurrentUser.UserId;
        DatabaseReference dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        
        string username = auth.CurrentUser.Email.Split('@')[0];
        string diffStr = currentDifficulty.ToString(); 

        
        dbRef.Child("leaderboard").Child(diffStr).Child(uid).Child("name").SetValueAsync(username);
        dbRef.Child("leaderboard").Child(diffStr).Child(uid).Child("time").SetValueAsync(elapsedTime);

        
        dbRef.Child("users").Child(uid).Child("savedGame").RemoveValueAsync();

        Debug.Log("Lưu kỷ lục lên Sv");
    }


    public void GameOverPvE(bool isWin)
    {
        isGameOver = true;
        isTimerRunning = false;
        pveResultPanel.SetActive(true);

        if (isWin)
        {
            pveResultTitle.text = "THẮNG!";
            pveResultTitle.color = Color.green;

            
            foreach (GameObject cell in uiCells)
            {
                cell.GetComponent<Image>().color = Color.green;
            }

            
            SaveRecordToFirebase();
            PlaySFX(winClip);
        }
        else
        {
            pveResultTitle.text = "THUA!";
            pveResultTitle.color = Color.red;

            
            foreach (GameObject cell in uiCells)
            {
                cell.GetComponent<Image>().color = new Color(1f, 0.5f, 0.5f); 
            }
            PlaySFX(loseClip);
        }

        
        if (pveResultTimeText != null)
        {
            pveResultTimeText.text = "Thời gian: " + timerText.text;
        }
    }

    
    
    
    bool GenerateSudoku()
    {
        for (int row = 0; row < 9; row++)
        {
            for (int col = 0; col < 9; col++)
            {
                if (solutionBoard[row, col] == 0)
                {
                    List<int> numbers = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
                    Shuffle(numbers);
                    foreach (int num in numbers)
                    {
                        if (IsValidForGeneration(row, col, num))
                        {
                            solutionBoard[row, col] = num;
                            if (GenerateSudoku()) return true;
                            solutionBoard[row, col] = 0;
                        }
                    }
                    return false;
                }
            }
        }
        return true;
    }
    bool IsValidForGeneration(int row, int col, int num)
    {
        for (int i = 0; i < 9; i++)
            if (solutionBoard[row, i] == num || solutionBoard[i, col] == num) return false;
        int startRow = (row / 3) * 3;
        int startCol = (col / 3) * 3;
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                if (solutionBoard[startRow + i, startCol + j] == num) return false;
        return true;
    }
    bool IsValidPlayerMove(int row, int col, int num)
    {
        playerBoard[row, col] = 0;
        for (int i = 0; i < 9; i++)
            if (playerBoard[row, i] == num || playerBoard[i, col] == num) { playerBoard[row, col] = num; return false; }
        int startRow = (row / 3) * 3;
        int startCol = (col / 3) * 3;
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                if (playerBoard[startRow + i, startCol + j] == num) { playerBoard[row, col] = num; return false; }
        playerBoard[row, col] = num;
        return true;
    }
    void Shuffle(List<int> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int temp = list[i];
            int randomIndex = Random.Range(i, list.Count);
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }
    void CreatePuzzle(Difficulty level)
    {
        for (int r = 0; r < 9; r++)
            for (int c = 0; c < 9; c++)
                puzzleBoard[r, c] = solutionBoard[r, c];

        int cellsToRemove = 0;
        switch (level)
        {
            case Difficulty.Easy: cellsToRemove = Random.Range(30, 36); break;
            case Difficulty.Normal: cellsToRemove = Random.Range(40, 46); break;
            case Difficulty.Hard: cellsToRemove = Random.Range(50, 56); break;
            case Difficulty.Expert: cellsToRemove = Random.Range(58, 63); break;
        }

        int count = 0;
        while (count < cellsToRemove)
        {
            int r = Random.Range(0, 9);
            int c = Random.Range(0, 9);
            if (puzzleBoard[r, c] != 0)
            {
                puzzleBoard[r, c] = 0;
                count++;
            }
        }
        for (int r = 0; r < 9; r++)
            for (int c = 0; c < 9; c++)
                playerBoard[r, c] = puzzleBoard[r, c];
    }
    void UpdateUI()
    {
        for (int row = 0; row < 9; row++)
        {
            for (int col = 0; col < 9; col++)
            {
                int cellIndex = row * 9 + col;
                TextMeshProUGUI textUI = uiCells[cellIndex].GetComponentInChildren<TextMeshProUGUI>();

                
                if (puzzleBoard[row, col] != 0)
                {
                    textUI.text = puzzleBoard[row, col].ToString();
                    textUI.color = Color.black; 
                }
                
                else if (playerBoard[row, col] != 0)
                {
                    textUI.text = playerBoard[row, col].ToString();

                    if (IsValidPlayerMove(row, col, playerBoard[row, col]))
                    {
                        textUI.color = Color.blue; 
                    }
                    else
                    {
                        textUI.color = Color.red; 
                    }
                }
                
                else
                {
                    textUI.text = "";
                }
            }
        }
    }


    
    
    
    void StartPvPMode()
    {
        isHost = PlayerPrefs.GetInt("IsHost", 0) == 1;
        pvpRoomId = PlayerPrefs.GetString("PvPRoomId", "");
        pvpDiff = PlayerPrefs.GetString("PvPDiff", "Normal");

        
        hintButton.SetActive(false);
        pauseButton.SetActive(false);
        surrenderButton.SetActive(true);
        surrenderConfirmPanel.SetActive(false);
        pvpResultPanel.SetActive(false);

        if (isHost)
        {
            
            GenerateSudoku();
            CreatePuzzle((Difficulty)System.Enum.Parse(typeof(Difficulty), pvpDiff));

            PvPBoardData boardData = new PvPBoardData();
            for (int i = 0; i < 81; i++)
            {
                boardData.puzzle[i] = puzzleBoard[i / 9, i % 9];
                boardData.solution[i] = solutionBoard[i / 9, i % 9];
            }

            string json = JsonUtility.ToJson(boardData);
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("board").SetRawJsonValueAsync(json);

            SetupGameRules();
            UpdateUI();
            StartGameTimer();
        }
        else
        {
            
            Debug.Log("Đang tải đề bài chung từ máy chủ...");
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("board").ValueChanged += DownloadPvPBoard;
        }

        
        dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("matchResult").ValueChanged += HandleMatchResult;
    }

    void DownloadPvPBoard(object sender, ValueChangedEventArgs args)
    {
        if (args.Snapshot.Exists)
        {
            
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("board").ValueChanged -= DownloadPvPBoard;

            string json = args.Snapshot.GetRawJsonValue();
            PvPBoardData boardData = JsonUtility.FromJson<PvPBoardData>(json);

            for (int i = 0; i < 81; i++)
            {
                puzzleBoard[i / 9, i % 9] = boardData.puzzle[i];
                solutionBoard[i / 9, i % 9] = boardData.solution[i];
                playerBoard[i / 9, i % 9] = 0;
            }

            SetupGameRules();
            UpdateUI();
            StartGameTimer();
        }
    }

    void StartGameTimer()
    {
        elapsedTime = 0f;
        isTimerRunning = true;
        isGameOver = false;
        isPaused = false;
    }

    
    public void OpenSurrenderConfirm() { surrenderConfirmPanel.SetActive(true); }
    public void CloseSurrenderConfirm() { surrenderConfirmPanel.SetActive(false); }

    public void ConfirmSurrender()
    {
        surrenderConfirmPanel.SetActive(false);
        DeclareMatchResult("surrender"); 
    }

    
    
    

    void DeclareMatchResult(string action)
    {
        isGameOver = true;
        isTimerRunning = false;

        
        Dictionary<string, object> resultData = new Dictionary<string, object>
        {
            { "endedBy", myUid },
            { "action", action }
        };
        dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("matchResult").SetValueAsync(resultData);
    }

    
    void HandleMatchResult(object sender, ValueChangedEventArgs args)
    {
        
        if (this == null || pvpResultPanel == null) return;

        if (args.Snapshot.Exists)
        {
            
            if (!args.Snapshot.HasChild("endedBy") || !args.Snapshot.HasChild("action")) return;

            string endedBy = args.Snapshot.Child("endedBy").Value.ToString();
            string action = args.Snapshot.Child("action").Value.ToString();

            isGameOver = true;
            isTimerRunning = false;
            bool isMe = (endedBy == myUid);

            if (action == "finish")
            {
                if (isMe) ShowPvPResult("THẮNG", "Tuyệt vời! Bạn đã hoàn thành ván đấu trước.", true);
                else ShowPvPResult("THUA", "Rất tiếc! Đối thủ đã giải xong trước bạn.", false);
            }
            else if (action == "surrender")
            {
                if (isMe) ShowPvPResult("THUA", "Bạn đã chấp nhận đầu hàng.", false);
                else ShowPvPResult("THẮNG", "Đối thủ đã quá áp lực và xin đầu hàng!", true);
            }

            
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("matchResult").ValueChanged -= HandleMatchResult;
        }
    }

    void ShowPvPResult(string title, string reason, bool isWin)
    {
        pvpResultPanel.SetActive(true);
        pvpResultTitle.text = title;
        pvpResultTitle.color = isWin ? Color.green : Color.red;
        pvpResultReason.text = reason;

        
        string statKey = isWin ? "pvp_wins" : "pvp_losses";
        dbRef.Child("users").Child(myUid).Child("pvpStats").Child(statKey).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            int currentStat = 0;
            if (task.IsCompleted && task.Result.Exists)
            {
                currentStat = int.Parse(task.Result.Value.ToString());
            }
            dbRef.Child("users").Child(myUid).Child("pvpStats").Child(statKey).SetValueAsync(currentStat + 1);
        });
    }

    void OnApplicationQuit()
    {
        if (PlayerPrefs.GetInt("IsPvP", 0) == 1 && !isGameOver)
        {
            DeclareMatchResult("surrender");
        }
    }

    
    public void ReturnToMainMenu()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    
    void OnDestroy()
    {
        if (dbRef != null && PlayerPrefs.GetInt("IsPvP", 0) == 1)
        {
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("board").ValueChanged -= DownloadPvPBoard;
            dbRef.Child("matchmaking").Child(pvpDiff).Child(pvpRoomId).Child("matchResult").ValueChanged -= HandleMatchResult;
        }
    }

    void PlaySFX(AudioClip clip)
    {
        if (sfxSource != null && clip != null)
        {
            sfxSource.PlayOneShot(clip);
        }
    }
}


[System.Serializable]
public class SaveData
{
    public int[] playerBoard1D = new int[81];
    public int[] puzzleBoard1D = new int[81];
    public int[] solutionBoard1D = new int[81];

    public float time;
    public int errors;
    public int difficulty;
}

[System.Serializable]
public class PvPBoardData
{
    public int[] puzzle = new int[81];
    public int[] solution = new int[81];
}