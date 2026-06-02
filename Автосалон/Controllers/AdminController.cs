using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using Автосалон.Models;
using Автосалон.Services;

namespace Автосалон.Controllers
{
    [Authorize(Roles = "Admin, Manager")]
    public class AdminController : Controller
    {
        private readonly DatabaseHelper _dbHelper;

        public AdminController(DatabaseHelper dbHelper)
        {
            _dbHelper = dbHelper;
        }

        public IActionResult Index()
        {
            string statsQuery = @"
                SELECT 
                    COUNT(*) as Total,
                    ISNULL(SUM(CASE WHEN r.Status = N'Завершена' THEN 1 ELSE 0 END), 0) as Approved,
                    ISNULL(SUM(CASE WHEN r.Status = N'Завершена' AND r.RequestType = N'Покупка' THEN c.Price ELSE 0 END), 0) as Revenue
                FROM Requests r
                LEFT JOIN Cars c ON r.CarVIN = c.VIN";

            var dtStats = _dbHelper.ExecuteQuery(statsQuery);

            int totalRequests = 0;
            int approvedRequests = 0;
            decimal totalRevenue = 0;

            if (dtStats.Rows.Count > 0)
            {
                var row = dtStats.Rows[0];
                totalRequests = Convert.ToInt32(row["Total"]);
                approvedRequests = Convert.ToInt32(row["Approved"]);
                totalRevenue = Convert.ToDecimal(row["Revenue"]);
            }

            ViewBag.TotalRequests = totalRequests;
            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.Conversion = totalRequests > 0 ? (approvedRequests * 100 / totalRequests) : 0;

            string chartQuery = @"
                SELECT TOP 5 c.Mark, COUNT(*) as Count
                FROM Requests r
                JOIN Cars c ON r.CarVIN = c.VIN
                WHERE r.Status = N'Завершена' AND r.RequestType = N'Покупка'
                GROUP BY c.Mark
                ORDER BY Count DESC";

            var dtChart = _dbHelper.ExecuteQuery(chartQuery);
            var labels = new List<string>();
            var data = new List<int>();

            foreach (DataRow row in dtChart.Rows)
            {
                labels.Add(row["Mark"].ToString());
                data.Add(Convert.ToInt32(row["Count"]));
            }

            ViewBag.ChartLabels = System.Text.Json.JsonSerializer.Serialize(labels);
            ViewBag.ChartData = System.Text.Json.JsonSerializer.Serialize(data);

            return View();
        }

        [HttpGet]
        public IActionResult Requests(string filter = "Новая")
        {
            var requests = new List<RequestViewModel>();
            var parameters = new List<SqlParameter>();

            string query = @"
                SELECT r.Id, c.Surname + ' ' + c.Name AS ClientName, c.Phone, 
                       cars.Mark + ' ' + cars.Model + ' (' + r.CarVIN + ')' AS CarInfo,
                       r.RequestType, r.RequestDate, r.Status
                FROM Requests r
                JOIN Clients c ON r.ClientId = c.Id
                JOIN Cars cars ON r.CarVIN = cars.VIN";

            if (!string.IsNullOrEmpty(filter) && filter != "Все")
            {
                query += " WHERE r.Status = @status";
                parameters.Add(new SqlParameter("@status", filter));
            }

            query += " ORDER BY r.RequestDate DESC";

            var dt = _dbHelper.ExecuteQuery(query, parameters.ToArray());

            foreach (DataRow row in dt.Rows)
            {
                requests.Add(new RequestViewModel
                {
                    Id = Convert.ToInt32(row["Id"]),
                    ClientName = row["ClientName"].ToString(),
                    Phone = row["Phone"].ToString(),
                    CarInfo = row["CarInfo"].ToString(),
                    RequestType = row["RequestType"].ToString(),
                    RequestDate = Convert.ToDateTime(row["RequestDate"]),
                    Status = row["Status"].ToString()
                });
            }

            ViewBag.CurrentFilter = filter;
            return View(requests);
        }

        [HttpGet]
        public IActionResult Cars(string search)
        {
            var cars = new List<Car>();
            var parameters = new List<SqlParameter>();
            string query = "SELECT * FROM Cars WHERE 1=1";

            if (!string.IsNullOrEmpty(search))
            {
                query += " AND (Mark LIKE @search OR Model LIKE @search OR VIN LIKE @search)";
                parameters.Add(new SqlParameter("@search", "%" + search + "%"));
            }

            var dt = _dbHelper.ExecuteQuery(query, parameters.ToArray());

            foreach (DataRow row in dt.Rows)
            {
                cars.Add(new Car
                {
                    VIN = row["VIN"].ToString(),
                    Mark = row["Mark"].ToString(),
                    Model = row["Model"].ToString(),
                    Year = Convert.ToInt32(row["Year"]),
                    BodyType = row["BodyType"].ToString(),
                    Price = Convert.ToDecimal(row["Price"]),
                    Status = row["Status"].ToString()
                });
            }
            return View(cars);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public IActionResult Users()
        {
            var users = new List<UserViewModel>();

            string query = "SELECT Id, Username, Role FROM Users";
            var dt = _dbHelper.ExecuteQuery(query);

            foreach (DataRow row in dt.Rows)
            {
                users.Add(new UserViewModel
                {
                    Id = Convert.ToInt32(row["Id"]),
                    Login = row["Username"].ToString(),
                    Role = row["Role"].ToString()
                });
            }
            return View(users);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public IActionResult ChangeRole(int id, string role)
        {
            string query = "UPDATE Users SET Role = @role WHERE Id = @id";
            _dbHelper.ExecuteNonQuery(query, new[] {
                new SqlParameter("@role", role),
                new SqlParameter("@id", id)
            });

            TempData["SuccessMessage"] = "Роль пользователя успешно обновлена.";
            return RedirectToAction("Users");
        }

        [HttpGet]
        public IActionResult AddCar()
        {
            return View();
        }

        [HttpPost]
        public IActionResult AddCar(string vin, string mark, string model, int year, string bodyType, decimal price, string status, List<IFormFile> photos)
        {
            string query = "INSERT INTO Cars (VIN, Mark, Model, Year, BodyType, Price, Status) VALUES (@vin, @mark, @model, @year, @body, @price, @status)";
            _dbHelper.ExecuteNonQuery(query, new[] {
                new SqlParameter("@vin", vin),
                new SqlParameter("@mark", mark),
                new SqlParameter("@model", model),
                new SqlParameter("@year", year),
                new SqlParameter("@body", bodyType),
                new SqlParameter("@price", price),
                new SqlParameter("@status", status)
            });

            if (photos != null && photos.Count > 0)
            {
                for (int i = 0; i < photos.Count; i++)
                {
                    using (var ms = new MemoryStream())
                    {
                        photos[i].CopyTo(ms);
                        byte[] photoBytes = ms.ToArray();
                        bool isMain = (i == 0);

                        string photoQuery = "INSERT INTO CarPhotos (CarVIN, Photo, IsMain) VALUES (@vin, @photo, @isMain)";
                        _dbHelper.ExecuteNonQuery(photoQuery, new[] {
                            new SqlParameter("@vin", vin),
                            new SqlParameter("@photo", photoBytes),
                            new SqlParameter("@isMain", isMain)
                        });
                    }
                }
            }
            return RedirectToAction("Cars");
        }

        [HttpGet]
        public IActionResult DeleteCar(string id)
        {
            string query = "DELETE FROM Cars WHERE VIN = @vin";
            _dbHelper.ExecuteNonQuery(query, new[] { new SqlParameter("@vin", id) });

            return RedirectToAction("Cars");
        }

        [HttpGet]
        public IActionResult EditCar(string id)
        {
            string query = "SELECT * FROM Cars WHERE VIN = @vin";
            var dt = _dbHelper.ExecuteQuery(query, new[] { new SqlParameter("@vin", id) });

            if (dt.Rows.Count == 0) return NotFound();

            var row = dt.Rows[0];
            var car = new Car
            {
                VIN = row["VIN"].ToString(),
                Mark = row["Mark"].ToString(),
                Model = row["Model"].ToString(),
                Year = Convert.ToInt32(row["Year"]),
                BodyType = row["BodyType"].ToString(),
                Price = Convert.ToDecimal(row["Price"]),
                Status = row["Status"].ToString(),
                AllPhotosBase64 = new List<string>()
            };

            string photoQuery = "SELECT Photo, IsMain FROM CarPhotos WHERE CarVIN = @vin";
            var dtPhotos = _dbHelper.ExecuteQuery(photoQuery, new[] { new SqlParameter("@vin", id) });

            foreach (DataRow pRow in dtPhotos.Rows)
            {
                if (pRow["Photo"] != DBNull.Value)
                {
                    byte[] photoBytes = (byte[])pRow["Photo"];
                    string base64 = Convert.ToBase64String(photoBytes);
                    bool isMain = Convert.ToBoolean(pRow["IsMain"]);

                    if (isMain)
                    {
                        car.MainPhotoBase64 = base64;
                    }
                    else
                    {
                        car.AllPhotosBase64.Add(base64);
                    }
                }
            }

            return View(car);
        }

        [HttpPost]
        public IActionResult EditCar(string oldVin, Car car, IFormFile? mainPhoto, List<IFormFile>? otherPhotos)
        {
            ModelState.Remove("MainPhotoBase64");
            ModelState.Remove("AllPhotosBase64");
            ModelState.Remove("mainPhoto");
            ModelState.Remove("otherPhotos");

            if (!ModelState.IsValid) return View(car);

            string query = "UPDATE Cars SET VIN=@vin, Mark=@mark, Model=@model, Year=@year, BodyType=@body, Price=@price, Status=@status WHERE VIN=@oldVin";
            _dbHelper.ExecuteNonQuery(query, new[] {
                new SqlParameter("@vin", car.VIN),
                new SqlParameter("@mark", car.Mark),
                new SqlParameter("@model", car.Model),
                new SqlParameter("@year", car.Year),
                new SqlParameter("@body", car.BodyType),
                new SqlParameter("@price", car.Price),
                new SqlParameter("@status", car.Status),
                new SqlParameter("@oldVin", oldVin)
            });

            if (mainPhoto != null && mainPhoto.Length > 0)
            {
                _dbHelper.ExecuteNonQuery("DELETE FROM CarPhotos WHERE CarVIN = @vin AND IsMain = 1", new[] { new SqlParameter("@vin", car.VIN) });

                using (var ms = new MemoryStream())
                {
                    mainPhoto.CopyTo(ms);
                    _dbHelper.ExecuteNonQuery("INSERT INTO CarPhotos (CarVIN, Photo, IsMain) VALUES (@vin, @photo, 1)", new[] {
                        new SqlParameter("@vin", car.VIN),
                        new SqlParameter("@photo", ms.ToArray())
                    });
                }
            }

            if (otherPhotos != null && otherPhotos.Count > 0)
            {
                _dbHelper.ExecuteNonQuery("DELETE FROM CarPhotos WHERE CarVIN = @vin AND IsMain = 0", new[] { new SqlParameter("@vin", car.VIN) });

                foreach (var file in otherPhotos)
                {
                    using (var ms = new MemoryStream())
                    {
                        file.CopyTo(ms);
                        _dbHelper.ExecuteNonQuery("INSERT INTO CarPhotos (CarVIN, Photo, IsMain) VALUES (@vin, @photo, 0)", new[] {
                            new SqlParameter("@vin", car.VIN),
                            new SqlParameter("@photo", ms.ToArray())
                        });
                    }
                }
            }

            return RedirectToAction("Cars");
        }

        [HttpGet]
        [Authorize(Roles = "Admin,Manager")]
        public IActionResult SupportTickets()
        {
            var tickets = new List<AdminSupportTicketViewModel>();
            string query = @"
                SELECT t.Id, c.Surname + ' ' + c.Name AS ClientName, t.Topic, t.Question, t.Answer, t.CreatedAt, t.Status
                FROM SupportTickets t
                JOIN Clients c ON t.ClientId = c.Id
                ORDER BY t.CreatedAt DESC";

            var dt = _dbHelper.ExecuteQuery(query);

            foreach (DataRow row in dt.Rows)
            {
                tickets.Add(new AdminSupportTicketViewModel
                {
                    Id = Convert.ToInt32(row["Id"]),
                    ClientName = row["ClientName"].ToString(),
                    Topic = row["Topic"].ToString(),
                    Question = row["Question"].ToString(),
                    Answer = row["Answer"] != DBNull.Value ? row["Answer"].ToString() : null,
                    CreatedAt = Convert.ToDateTime(row["CreatedAt"]),
                    Status = row["Status"].ToString()
                });
            }
            return View(tickets);
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager")]
        public IActionResult AnswerTicket(int id, string answer)
        {
            string query = "UPDATE SupportTickets SET Answer = @answer, Status = N'Отвечен' WHERE Id = @id";
            _dbHelper.ExecuteNonQuery(query, new[] {
                new SqlParameter("@answer", answer),
                new SqlParameter("@id", id)
            });

            TempData["SuccessMessage"] = "Ответ успешно отправлен пользователю.";
            return RedirectToAction("SupportTickets");
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Manager")]
        public IActionResult UpdateRequestStatus(int id, string status)
        {
            string query = "UPDATE Requests SET Status = @status WHERE Id = @id";
            _dbHelper.ExecuteNonQuery(query, new[] {
                new SqlParameter("@status", SqlDbType.NVarChar) { Value = status },
                new SqlParameter("@id", id)
            });

            TempData["SuccessMessage"] = $"Статус заявки №{id} успешно изменен на «{status}».";

            return RedirectToAction("Requests");
        }

    }
}