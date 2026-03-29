using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject homePanel;
    public GameObject difficultyPanel;
    public Button continueButton; 
    public TextMeshProUGUI greetingText;

    [Header("Leaderboard UI")]
    public GameObject leaderboardPanel;
    public TextMeshProUGUI leaderboardText;

    [Header("PvP UI")]
    public GameObject matchmakingPanel;
    public TextMeshProUGUI matchmakingStatusText;
    
    private bool isPvPMode = false; 
    private string[] diffNames = { "Easy", "Normal", "Hard", "Expert" };
    

    
    private DatabaseReference dbRef;
    private string myUid;
    private string currentRoomId = "";
    private string currentDiffStr = "";

    
    private bool isMatchFound = false;

    void Start()
    {
        homePanel.SetActive(true);
        difficultyPanel.SetActive(false);
        if (matchmakingPanel != null) matchmakingPanel.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false); 

        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        if (auth.CurrentUser != null)
        {
            myUid = auth.CurrentUser.UserId;
            string username = auth.CurrentUser.Email.Split('@')[0];
            if (greetingText != null) greetingText.text = "Xin chào, " + username + "!";
        }

        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        CheckSavedGame();
    }

    
    void Update()
    {
        if (isMatchFound)
        {
            isMatchFound = false;
            
            PlayerPrefs.SetInt("IsPvP", 1); 
            SceneManager.LoadScene("GamePlay");
        }
    }

    void CheckSavedGame()
    {
        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        if (auth.CurrentUser != null)
        {
            string uid = auth.CurrentUser.UserId;
            DatabaseReference dbRef = FirebaseDatabase.DefaultInstance.RootReference;

            
            dbRef.Child("users").Child(uid).Child("savedGame").GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsCompleted && task.Result.Exists)
                {
                    
                    if (continueButton != null) continueButton.gameObject.SetActive(true);
                }
            });
        }
    }

    public void OnNewGameClicked()
    {
        isPvPMode = false; 
        PlayerPrefs.SetInt("IsPvP", 0); 
        PlayerPrefs.SetInt("IsLoadingSave", 0); 
        homePanel.SetActive(false);
        difficultyPanel.SetActive(true);
    }

    public void OnPvPClicked()
    {
        isPvPMode = true; 
        PlayerPrefs.SetInt("IsLoadingSave", 0); 
        homePanel.SetActive(false);
        difficultyPanel.SetActive(true);
    }


    public void StartGame(int difficultyIndex)
    {
        PlayerPrefs.SetInt("SelectedDifficulty", difficultyIndex);
        PlayerPrefs.Save();

        if (isPvPMode)
        {
            
            difficultyPanel.SetActive(false);
            matchmakingPanel.SetActive(true);
            FindOpponent(difficultyIndex);
        }
        else
        {
            
            SceneManager.LoadScene("GamePlay");
        }
    }

    
    void FindOpponent(int diffIndex)
    {
        matchmakingStatusText.text = "Đang tìm đối thủ...";
        currentDiffStr = diffNames[diffIndex];
        PlayerPrefs.SetString("PvPDiff", currentDiffStr);

        
        dbRef.Child("matchmaking").Child(currentDiffStr).OrderByChild("status").EqualTo("waiting").LimitToFirst(1).GetValueAsync().ContinueWithOnMainThread(task => 
        {
            if (task.IsFaulted) { matchmakingStatusText.text = "Lỗi mạng!"; return; }

            DataSnapshot snapshot = task.Result;
            if (snapshot.Exists && snapshot.ChildrenCount > 0)
            {
                
                
                PlayerPrefs.SetInt("IsHost", 0);
                foreach(var child in snapshot.Children) { currentRoomId = child.Key; break; }

                matchmakingStatusText.text = "Đã thấy đối thủ! Đang vào trận...";
                
                
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("player2").SetValueAsync(myUid);
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("status").SetValueAsync("ready");

                
                PlayerPrefs.SetString("PvPRoomId", currentRoomId);
                isMatchFound = true; 
            }
            else
            {
                
                PlayerPrefs.SetInt("IsHost", 1);
                currentRoomId = dbRef.Child("matchmaking").Child(currentDiffStr).Push().Key; 
                
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("player1").SetValueAsync(myUid);
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("status").SetValueAsync("waiting");

                PlayerPrefs.SetString("PvPRoomId", currentRoomId);

                
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("status").ValueChanged += HandleRoomStatusChanged;
            }
        });
    }

    
    void HandleRoomStatusChanged(object sender, ValueChangedEventArgs args)
    {
        if (args.DatabaseError != null) return;
        if (args.Snapshot != null && args.Snapshot.Value != null)
        {
            string status = args.Snapshot.Value.ToString();
            if (status == "ready")
            {
                
                dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("status").ValueChanged -= HandleRoomStatusChanged;
                
                
                isMatchFound = true; 
            }
        }
    }

    
    public void CancelMatchmaking()
    {
        if (!string.IsNullOrEmpty(currentRoomId))
        {
            
            dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).Child("status").ValueChanged -= HandleRoomStatusChanged;
            
            dbRef.Child("matchmaking").Child(currentDiffStr).Child(currentRoomId).RemoveValueAsync();
            currentRoomId = "";
        }
        
        matchmakingPanel.SetActive(false);
        homePanel.SetActive(true);
    }

    public void OnContinueClicked()
    {
        PlayerPrefs.SetInt("IsPvP", 0);
        
        PlayerPrefs.SetInt("IsLoadingSave", 1);
        SceneManager.LoadScene("GamePlay");
    }

    public void OnBackClicked()
    {
        isPvPMode = false;
        homePanel.SetActive(true);
        difficultyPanel.SetActive(false);
    }

    public void OpenLeaderboard()
    {
        leaderboardPanel.SetActive(true);
        leaderboardText.text = "Đang tải dữ liệu từ máy chủ...";

        DatabaseReference dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        
        
        dbRef.Child("leaderboard").Child("Expert").OrderByChild("time").LimitToFirst(5).GetValueAsync().ContinueWithOnMainThread(task => 
        {
            if (task.IsFaulted)
            {
                leaderboardText.text = "Lỗi kết nối máy chủ!";
                return;
            }

            DataSnapshot snapshot = task.Result;
            if (!snapshot.Exists)
            {
                leaderboardText.text = "Chưa có kỷ lục Chuyên gia nào được lập!";
                return;
            }

            
            string boardString = "";
            int rank = 1;

            foreach (DataSnapshot child in snapshot.Children)
            {
                
                string name = child.Child("name").Value.ToString();
                float timeInSeconds = float.Parse(child.Child("time").Value.ToString());

                
                int minutes = Mathf.FloorToInt(timeInSeconds / 60F);
                int seconds = Mathf.FloorToInt(timeInSeconds - minutes * 60);
                string timeStr = string.Format("{0:00}:{1:00}", minutes, seconds);

                
                boardString += "<color=yellow>TOP " + rank + ".</color> " + name + " <color=green>[" + timeStr + "]</color>\n\n";
                rank++;
            }

            
            leaderboardText.text = boardString;
        });
    }

    
    public void CloseLeaderboard()
    {
        leaderboardPanel.SetActive(false);
    }

    void OnApplicationQuit()
    {
        CancelMatchmaking(); 
    }

    
    public void OnLogOutClicked()
    {
        
        FirebaseAuth.DefaultInstance.SignOut();
        
        
        PlayerPrefs.DeleteKey("IsPvP");
        PlayerPrefs.DeleteKey("IsLoadingSave");
        PlayerPrefs.Save();

        Debug.Log("Đã đăng xuất thành công!");

        
        SceneManager.LoadScene("AuthScene");
    }

}


