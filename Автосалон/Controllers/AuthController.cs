using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Автосалон.Services;
using System.Collections.Generic;
using System.Threading.Tasks;
using System;

namespace Автосалон.Controllers
{
    public class AuthController : Controller
    {
        private readonly DatabaseHelper _dbHelper;

        public AuthController(DatabaseHelper dbHelper)
        {
            _dbHelper = dbHelper;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string username, string password)
        {
            // Вытягиваем данные пользователя ТОЛЬКО по логину
            string query = "SELECT Id, Role, ClientId, Password FROM Users WHERE Username = @u";
            var parameters = new[]
            {
                new SqlParameter("@u", username)
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);

            if (dt.Rows.Count > 0)
            {
                var row = dt.Rows[0];
                string storedHash = row["Password"].ToString();

                // Сверяем введенный пароль с хешем из базы
                if (PasswordHelper.VerifyPassword(storedHash, password))
                {
                    string role = row["Role"].ToString();
                    string userId = row["Id"].ToString();

                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.Name, username),
                        new Claim(ClaimTypes.Role, role),
                        new Claim(ClaimTypes.NameIdentifier, userId)
                    };

                    if (row["ClientId"] != DBNull.Value)
                    {
                        claims.Add(new Claim("ClientId", row["ClientId"].ToString()));
                    }

                    var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

                    TempData["SuccessMessage"] = "Вы успешно авторизовались в системе.";

                    if (role == "Admin" || role == "Manager")
                    {
                        return RedirectToAction("Index", "Admin");
                    }
                    else
                    {
                        return RedirectToAction("Index", "Catalog");
                    }
                }
            }

            ViewBag.Error = "Неверный логин или пароль";
            return View();
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Register(string surname, string name, string patronymic, string phone, string username, string password)
        {
            try
            {
                string checkQuery = "SELECT COUNT(*) FROM Users WHERE Username = @u";
                var checkDt = _dbHelper.ExecuteQuery(checkQuery, new[] { new SqlParameter("@u", username) });
                if (Convert.ToInt32(checkDt.Rows[0][0]) > 0)
                {
                    ViewBag.Error = "Такой логин уже существует!";
                    return View();
                }

                string clientQuery = "INSERT INTO Clients (Surname, Name, Patronymic, Phone, Address) OUTPUT INSERTED.Id VALUES (@sur, @name, @patr, @phone, 'Не указан')";
                var clientParams = new[] {
                    new SqlParameter("@sur", surname),
                    new SqlParameter("@name", name),
                    new SqlParameter("@patr", string.IsNullOrEmpty(patronymic) ? "" : patronymic),
                    new SqlParameter("@phone", phone)
                };

                var dt = _dbHelper.ExecuteQuery(clientQuery, clientParams);
                int newClientId = Convert.ToInt32(dt.Rows[0][0]);

                // Хешируем пароль перед записью в БД
                string hashedPassword = PasswordHelper.HashPassword(password);

                string userQuery = "INSERT INTO Users (Username, Password, Role, ClientId) VALUES (@login, @pwd, 'Client', @clientId)";
                _dbHelper.ExecuteNonQuery(userQuery, new[] {
                    new SqlParameter("@login", username),
                    new SqlParameter("@pwd", hashedPassword),
                    new SqlParameter("@clientId", newClientId)
                });

                TempData["SuccessMessage"] = "Регистрация прошла успешно! Теперь вы можете войти в систему.";
                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Ошибка при регистрации: " + ex.Message;
                return View();
            }
        }

        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }
    }
}