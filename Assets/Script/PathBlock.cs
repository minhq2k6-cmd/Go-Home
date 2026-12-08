using UnityEngine;

public class PathBlock : MonoBehaviour
{
    
    [Header("Vai trò của khối này")]
    public bool isStart = false; // Tích vào nếu là Nhà Kho (Xuất phát)
    public bool isEnd = false;   // Tích vào nếu là Khách hàng (Đích)

    [Header("Các cổng mở kết nối")]
    
    public bool connectUp;
    public bool connectDown;
    public bool connectLeft;
    public bool connectRight;
}