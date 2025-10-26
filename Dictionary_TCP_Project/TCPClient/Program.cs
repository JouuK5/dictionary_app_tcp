using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TCPClient
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("==== TCP DICTIONARY CLIENT ====");

            while (true)
            {
                try
                {
                    string ip = "127.0.0.1";
                    int port = 12345;

                    Socket client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    client.Connect(new IPEndPoint(IPAddress.Parse(ip), port));
                    Console.WriteLine("Đã kết nối tới server.");

             
                    ReceiveAndPrint(client);
                    string choice = Console.ReadLine();
                    Send(client, choice);

                    if (choice == "1" || choice == "2")
                    {
                        ReceiveAndPrint(client);
                        string username = Console.ReadLine();
                        Send(client, username);

                        ReceiveAndPrint(client);
                        string password = ReadHiddenPassword();
                        Send(client, password);
                    }
                    else
                    {
                        Console.WriteLine("❌ Lựa chọn không hợp lệ.");
                        client.Close();
                        continue;
                    }

                    string loginResponse = Receive(client);
                    Console.Write(loginResponse);

                    if (loginResponse.IndexOf("thành công", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        Console.WriteLine("\nĐăng nhập thất bại. Quay lại đăng nhập...\n");
                        client.Close();
                        continue;
                    }

                
                    Console.WriteLine("\n--- Bắt đầu sử dụng từ điển ---");
                    ReceiveAndPrint(client); 

                    while (true)
                    {
                        Console.Write("\nNhập từ để tra: ");
                        string word = Console.ReadLine()?.Trim() ?? "";
                        if (string.IsNullOrEmpty(word)) continue;

                        Send(client, word);

                        if (word.Equals("exit", StringComparison.OrdinalIgnoreCase))
                        {
                            ReceiveAndPrint(client);
                            client.Close();
                            return;
                        }

                        if (word.Equals("logout", StringComparison.OrdinalIgnoreCase))
                        {
                            ReceiveAndPrint(client);
                            client.Close();
                            Console.WriteLine("\n🔄 Quay lại màn hình đăng nhập...\n");
                            break;
                        }

                        ReceiveAndPrint(client);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("❌ Lỗi: " + ex.Message);
                    Thread.Sleep(1000);
                }
            }
        }

        // === HÀM HỖ TRỢ ===
        static void Send(Socket client, string message)
        {
            byte[] buffer = Encoding.UTF8.GetBytes(message);
            client.Send(buffer);
        }

        static void ReceiveAndPrint(Socket client)
        {
            Console.Write(Receive(client));
        }

        static string Receive(Socket client)
        {
            byte[] buffer = new byte[4096];
            int received = client.Receive(buffer);
            return Encoding.UTF8.GetString(buffer, 0, received);
        }

        static string ReadHiddenPassword()
        {
            StringBuilder password = new StringBuilder();
            ConsoleKeyInfo keyInfo;
            while (true)
            {
                keyInfo = Console.ReadKey(intercept: true);
                if (keyInfo.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    break;
                }
                else if (keyInfo.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password.Length--;
                        Console.Write("\b \b");
                    }
                }
                else
                {
                    password.Append(keyInfo.KeyChar);
                    Console.Write("*");
                }
            }
            return password.ToString();
        }
    }
}
