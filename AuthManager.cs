using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions; 

public class AuthManager : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TextMeshProUGUI messageText;

    private FirebaseAuth auth;

    void Start()
    {
        
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                auth = FirebaseAuth.DefaultInstance;
                
                
                if (auth.CurrentUser != null)
                {
                    messageText.text = "Đang tự động đăng nhập...";
                    messageText.color = Color.green;
                    
                    
                    SceneManager.LoadScene("MainMenu");
                    return;
                }
                
                
                messageText.text = "Máy chủ đã sẵn sàng!";
                messageText.color = Color.green;
            }
            else
            {
                messageText.text = "Lỗi kết nối máy chủ!";
                messageText.color = Color.red;
            }
        });
    }

    
    public void OnRegisterClicked()
    {

        if (auth == null)
        {
            messageText.text = "Máy chủ chưa sẵn sàng, vui lòng đợi!";
            messageText.color = Color.red;
            return;
        }
        string email = emailInput.text;
        string password = passwordInput.text;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            messageText.text = "Vui lòng nhập Email và Mật khẩu!";
            messageText.color = Color.red;
            return;
        }

        messageText.text = "Đang tạo tài khoản...";
        messageText.color = Color.yellow;

        
        auth.CreateUserWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                messageText.text = "Lỗi: " + task.Exception.GetBaseException().Message;
                messageText.color = Color.red;
                return;
            }

            
            FirebaseUser newUser = task.Result.User;
            messageText.text = "Đăng ký thành công! Đang vào game...";
            messageText.color = Color.green;

            
            SceneManager.LoadScene("MainMenu");
        });
    }

    
    public void OnLoginClicked()
    {

        if (auth == null)
        {
            messageText.text = "Máy chủ chưa sẵn sàng, vui lòng đợi!";
            messageText.color = Color.red;
            return;
        }
        string email = emailInput.text;
        string password = passwordInput.text;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            messageText.text = "Vui lòng nhập Email và Mật khẩu!";
            messageText.color = Color.red;
            return;
        }

        messageText.text = "Đang đăng nhập...";
        messageText.color = Color.yellow;

        
        auth.SignInWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                messageText.text = "Đăng nhập thất bại! Sai Email hoặc Mật khẩu.";
                messageText.color = Color.red;
                return;
            }

            
            FirebaseUser user = task.Result.User;
            messageText.text = "Xin chào, " + user.Email + "!";
            messageText.color = Color.green;

            
            SceneManager.LoadScene("MainMenu");
        });
    }
}