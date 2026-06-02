using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using Автосалон.Models;
using Автосалон.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Linq;

namespace Автосалон.Controllers
{
    public class CatalogController : Controller
    {
        // Вот эти две вещи ты случайно удалил!
        private readonly DatabaseHelper _dbHelper;

        public CatalogController(DatabaseHelper dbHelper)
        {
            _dbHelper = dbHelper;
        }

        [HttpGet]
        public IActionResult Index(string mark, string bodyType, string sortBy)
        {
            var cars = new List<Car>();
            var parameters = new List<Microsoft.Data.SqlClient.SqlParameter>();

            string query = @"
        SELECT c.VIN, c.Mark, c.Model, c.Year, c.BodyType, c.Price, c.Status, p.Photo 
        FROM Cars c 
        LEFT JOIN CarPhotos p ON c.VIN = p.CarVIN AND p.IsMain = 1
        WHERE c.Status != N'Продан'";

            if (!string.IsNullOrEmpty(mark))
            {
                query += " AND c.Mark LIKE @mark";
                parameters.Add(new Microsoft.Data.SqlClient.SqlParameter("@mark", "%" + mark + "%"));
            }

            if (!string.IsNullOrEmpty(bodyType))
            {
                query += " AND c.BodyType = @bodyType";
                parameters.Add(new Microsoft.Data.SqlClient.SqlParameter("@bodyType", bodyType));
            }

            switch (sortBy)
            {
                case "cheap": query += " ORDER BY c.Price ASC"; break;
                case "expensive": query += " ORDER BY c.Price DESC"; break;
                case "popular": query += " ORDER BY c.Year DESC"; break;
                default: query += " ORDER BY c.Price ASC"; break;
            }

            System.Data.DataTable dt = _dbHelper.ExecuteQuery(query, parameters.ToArray());

            foreach (System.Data.DataRow row in dt.Rows)
            {
                var car = new Car
                {
                    VIN = row["VIN"].ToString(),
                    Mark = row["Mark"].ToString(),
                    Model = row["Model"].ToString(),
                    Year = row["Year"] != DBNull.Value ? System.Convert.ToInt32(row["Year"]) : 0,
                    BodyType = row["BodyType"].ToString(),
                    Price = row["Price"] != DBNull.Value ? System.Convert.ToDecimal(row["Price"]) : 0,
                    Status = row["Status"].ToString()
                };

                if (row["Photo"] != DBNull.Value)
                {
                    byte[] photoBytes = (byte[])row["Photo"];
                    car.MainPhotoBase64 = System.Convert.ToBase64String(photoBytes);
                }

                cars.Add(car);
            }

            var dtMarks = _dbHelper.ExecuteQuery("SELECT DISTINCT Mark FROM Cars WHERE Status != N'Продан'");
            var marksList = new List<string>();
            foreach (System.Data.DataRow r in dtMarks.Rows)
            {
                marksList.Add(r["Mark"].ToString());
            }
            ViewBag.Marks = marksList;

            return View(cars);
        }

        [HttpGet("/Catalog/Details/{id}")]
        public IActionResult Details(string id)
        {
            string query = "SELECT * FROM Cars WHERE VIN = @vin";
            System.Data.DataTable dt = _dbHelper.ExecuteQuery(query, new[] { new Microsoft.Data.SqlClient.SqlParameter("@vin", id) });

            if (dt.Rows.Count == 0) return NotFound();

            var row = dt.Rows[0];
            var car = new Car
            {
                VIN = row["VIN"].ToString(),
                Mark = row["Mark"].ToString(),
                Model = row["Model"].ToString(),
                Year = System.Convert.ToInt32(row["Year"]),
                BodyType = row["BodyType"].ToString(),
                Price = System.Convert.ToDecimal(row["Price"]),
                Status = row["Status"].ToString()
            };

            string photoQuery = "SELECT Photo FROM CarPhotos WHERE CarVIN = @vin ORDER BY IsMain DESC";
            System.Data.DataTable photoDt = _dbHelper.ExecuteQuery(photoQuery, new[] { new Microsoft.Data.SqlClient.SqlParameter("@vin", id) });

            foreach (System.Data.DataRow pRow in photoDt.Rows)
            {
                byte[] photoBytes = (byte[])pRow["Photo"];
                car.AllPhotosBase64.Add(System.Convert.ToBase64String(photoBytes));
            }

            return View(car);
        }

        [HttpPost]
        [Authorize(Roles = "Client")]
        public IActionResult SubmitRequest(string vin, string requestType)
        {
            var clientIdClaim = User.Claims.FirstOrDefault(c => c.Type == "ClientId");

            if (clientIdClaim == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            int clientId = int.Parse(clientIdClaim.Value);

            string query = @"INSERT INTO Requests (ClientId, CarVIN, RequestDate, RequestType, Status) 
                     VALUES (@clientId, @vin, GETDATE(), @type, N'Новая')";

            _dbHelper.ExecuteNonQuery(query, new[] {
        new SqlParameter("@clientId", clientId),
        new SqlParameter("@vin", vin),
        new SqlParameter("@type", requestType)
    });

            TempData["SuccessMessage"] = "Ваша заявка успешно отправлена! Менеджер свяжется с вами в ближайшее время.";

            return RedirectToAction("Details", new { id = vin });
        }
    }
}