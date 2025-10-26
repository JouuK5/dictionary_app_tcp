using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TCPServer
{
    class Program
    {
        static string dictPath = "dictionary.txt";
        static string usersFile = "users.txt";
        static string historyFolder = "histories";
        static Dictionary<string, string> dictionary;
        static Dictionary<Socket, string> loggedUsers = new Dictionary<Socket, string>();

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("==== TCP MULTI-CLIENT DICTIONARY SERVER ====");

            Directory.CreateDirectory(historyFolder);
            dictionary = LoadDictionary(dictPath);
            if (!File.Exists(usersFile)) File.WriteAllText(usersFile, "", Encoding.UTF8);

            Console.WriteLine($"Đã nạp {dictionary.Count} từ trong từ điển.\n");

            Socket server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            IPEndPoint ep = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 12345);
            server.Bind(ep);
            server.Listen(10);

            Console.WriteLine("Server đang chạy trên 127.0.0.1:12345");
            Console.WriteLine("Chờ các client kết nối...\n");

            while (true)
            {
                Socket client = server.Accept();
                Thread thread = new Thread(() => HandleClient(client));
                thread.Start();
            }
        }

        static void HandleClient(Socket client)
        {
            string clientIP = ((IPEndPoint)client.RemoteEndPoint).Address.ToString();
            Console.WriteLine($"Client {clientIP} đã kết nối!");

            try
            {
                while (true)
                {
                    string username = AuthenticateUser(client);
                    if (username == null)
                    {
                        client.Close();
                        Console.WriteLine($"Client {clientIP} ngắt kết nối khi đăng nhập.");
                        return;
                    }

                    lock (loggedUsers) loggedUsers[client] = username;
                    client.Send(Encoding.UTF8.GetBytes($"Đăng nhập thành công! Xin chào {username}.\n"));

                    string help = "\nLệnh hỗ trợ:\n" +
                                  " • Gõ từ để tra (Anh hoặc Việt)\n" +
                                  " • 'history' → xem 10 từ gần nhất\n" +
                                  " • 'clear history' → xóa lịch sử\n" +
                                  " • 'logout' → đăng xuất\n" +
                                  " • 'exit' → thoát chương trình\n";
                    client.Send(Encoding.UTF8.GetBytes(help));

                    bool stayLoggedIn = true;
                    while (stayLoggedIn)
                    {
                        string word = Receive(client)?.Trim();
                        if (string.IsNullOrEmpty(word)) continue;

                        string result = "";

                        switch (word.ToLower())
                        {
                            case "exit":
                                client.Send(Encoding.UTF8.GetBytes("Tạm biệt!\n"));
                                client.Close();
                                Console.WriteLine($"Client {clientIP} đã thoát.\n");
                                return;

                            case "logout":
                                client.Send(Encoding.UTF8.GetBytes("Đã đăng xuất thành công!\n"));
                                lock (loggedUsers) loggedUsers.Remove(client);
                                stayLoggedIn = false;
                                break;

                            case "history":
                                result = GetHistory(username);
                                break;

                            case "clear history":
                                result = ClearHistory(username);
                                break;

                            default:
                                result = TranslateWord(word);
                                SaveHistory(username, word, result);
                                break;
                        }

                        if (!string.IsNullOrEmpty(result))
                            client.Send(Encoding.UTF8.GetBytes(result + "\n"));
                    }
                    // Sau khi logout → quay lại login
                }
            }
            catch (SocketException)
            {
                Console.WriteLine($"Client {clientIP} đã ngắt kết nối đột ngột.");
            }
            finally
            {
                lock (loggedUsers)
                {
                    if (loggedUsers.ContainsKey(client))
                        loggedUsers.Remove(client);
                }
                client.Close();
                Console.WriteLine($"Client {clientIP} đã ngắt kết nối.\n");
            }
        }

        static string AuthenticateUser(Socket client)
        {
            while (true)
            {
                client.Send(Encoding.UTF8.GetBytes("\nĐăng nhập hoặc đăng ký tài khoản:\n1. login\n2. register\nChọn (1/2): "));
                string choice = Receive(client)?.Trim();
                if (string.IsNullOrEmpty(choice)) return null;

                if (choice == "1")
                {
                    client.Send(Encoding.UTF8.GetBytes("Tên đăng nhập: "));
                    string username = Receive(client)?.Trim();
                    client.Send(Encoding.UTF8.GetBytes("Mật khẩu: "));
                    string password = Receive(client)?.Trim();

                    if (ValidateUser(username, password))
                    {
                        lock (loggedUsers)
                        {
                           
                            if (loggedUsers.ContainsValue(username))
                            {
                                client.Send(Encoding.UTF8.GetBytes($"Tài khoản '{username}' đang được sử dụng. Hãy kiểm tra lại.\n"));
                                continue;
                            }
                        }

                        client.Send(Encoding.UTF8.GetBytes(" Đăng nhập thành công!\n"));
                        return username;
                    }
                    else
                    {
                        client.Send(Encoding.UTF8.GetBytes(" Sai tên đăng nhập hoặc mật khẩu. Thử lại.\n"));
                        continue;
                    }
                }
                else if (choice == "2")
                {
                    client.Send(Encoding.UTF8.GetBytes("Chọn tên đăng nhập mới: "));
                    string username = Receive(client)?.Trim();
                    client.Send(Encoding.UTF8.GetBytes("Nhập mật khẩu: "));
                    string password = Receive(client)?.Trim();

                    if (RegisterUser(username, password))
                    {
                        client.Send(Encoding.UTF8.GetBytes("Tạo tài khoản thành công!\n"));
                        return username;
                    }
                    else
                    {
                        client.Send(Encoding.UTF8.GetBytes("Tên đăng nhập đã tồn tại.\n"));
                        continue;
                    }
                }
                else
                {
                    client.Send(Encoding.UTF8.GetBytes("Lựa chọn không hợp lệ.\n"));
                }
            }
        }

      
        static string Receive(Socket client)
        {
            byte[] buffer = new byte[1024];
            int len = client.Receive(buffer);
            return Encoding.UTF8.GetString(buffer, 0, len);
        }

        static bool ValidateUser(string username, string password)
        {
            foreach (var line in File.ReadAllLines(usersFile, Encoding.UTF8))
            {
                string[] parts = line.Split('=');
                if (parts.Length == 2 && parts[0] == username && parts[1] == password)
                    return true;
            }
            return false;
        }

        static bool RegisterUser(string username, string password)
        {
            foreach (var line in File.ReadAllLines(usersFile, Encoding.UTF8))
            {
                string[] parts = line.Split('=');
                if (parts.Length == 2 && parts[0] == username)
                    return false;
            }
            File.AppendAllText(usersFile, $"{username}={password}\n", Encoding.UTF8);
            return true;
        }

        static string TranslateWord(string word)
        {
            if (dictionary.ContainsKey(word))
                return $"→ {word}: {dictionary[word]}";

            foreach (var kv in dictionary)
            {
                if (kv.Value.Equals(word, StringComparison.OrdinalIgnoreCase))
                    return $"→ {word}: {kv.Key}";
            }
            return $"Không tìm thấy từ '{word}'.";
        }

        static Dictionary<string, string> LoadDictionary(string filePath)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(filePath))
            {
                File.WriteAllText(filePath, "apple=quả táo\nred=màu đỏ\ncat=con mèo\n", Encoding.UTF8);
            }

            foreach (var line in File.ReadAllLines(filePath, Encoding.UTF8))
            {
                string[] parts = line.Split('=');
                if (parts.Length == 2)
                    dict[parts[0].Trim()] = parts[1].Trim();
            }
            return dict;
        }

        static void SaveHistory(string username, string input, string output)
        {
            string file = Path.Combine(historyFolder, $"{username}_history.txt");
            string log = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {output}";
            File.AppendAllText(file, log + Environment.NewLine, Encoding.UTF8);
        }
        static string GetHistory(string username)
        {
            string file = Path.Combine(historyFolder, $"{username}_history.txt");
            if (!File.Exists(file)) return "Chưa có lịch sử tra từ nào.";

            string[] lines = File.ReadAllLines(file, Encoding.UTF8);
            if (lines.Length == 0) return "Chưa có lịch sử tra từ nào.";

            int take = Math.Min(10, lines.Length);
            string[] recent = new string[take];
            Array.Copy(lines, lines.Length - take, recent, 0, take);
            return string.Join("\n", recent);
        }



        static string ClearHistory(string username)
        {
            string file = Path.Combine(historyFolder, $"{username}_history.txt");
            if (File.Exists(file)) File.WriteAllText(file, "", Encoding.UTF8);
            return "Đã xóa lịch sử.";
        }
    }
}
