using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Автосалон.Models;
using Автосалон.Services;

namespace Автосалон.Controllers
{
    [Authorize(Roles = "Client")]
    public class ClientController : Controller
    {
        private readonly DatabaseHelper _dbHelper;

        public ClientController(DatabaseHelper dbHelper)
        {
            _dbHelper = dbHelper;
        }

        [HttpGet]
        public IActionResult MyRequests()
        {
            var clientIdClaim = User.Claims.FirstOrDefault(c => c.Type == "ClientId");
            int clientId = int.Parse(clientIdClaim.Value);

            var requests = new List<RequestViewModel>();
            string query = @"
                SELECT r.Id, cars.Mark + ' ' + cars.Model + ' (' + r.CarVIN + ')' AS CarInfo,
                       r.RequestType, r.RequestDate, r.Status
                FROM Requests r
                JOIN Cars cars ON r.CarVIN = cars.VIN
                WHERE r.ClientId = @clientId
                ORDER BY r.RequestDate DESC";

            DataTable dt = _dbHelper.ExecuteQuery(query, new[] { new SqlParameter("@clientId", clientId) });

            foreach (DataRow row in dt.Rows)
            {
                requests.Add(new RequestViewModel
                {
                    Id = Convert.ToInt32(row["Id"]),
                    ClientName = "",
                    Phone = "",
                    CarInfo = row["CarInfo"].ToString(),
                    RequestType = row["RequestType"].ToString(),
                    RequestDate = Convert.ToDateTime(row["RequestDate"]),
                    Status = row["Status"].ToString()
                });
            }
            return View(requests);
        }

        [HttpGet]
        public IActionResult Support()
        {
            var clientIdClaim = User.Claims.FirstOrDefault(c => c.Type == "ClientId");
            int clientId = int.Parse(clientIdClaim.Value);

            var tickets = new List<SupportTicketViewModel>();
            string query = "SELECT Id, Topic, Question, Answer, CreatedAt, Status FROM SupportTickets WHERE ClientId = @clientId ORDER BY CreatedAt DESC";

            var dt = _dbHelper.ExecuteQuery(query, new[] { new SqlParameter("@clientId", clientId) });

            foreach (DataRow row in dt.Rows)
            {
                tickets.Add(new SupportTicketViewModel
                {
                    Id = Convert.ToInt32(row["Id"]),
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
        public IActionResult CreateTicket(string topic, string question)
        {
            var clientIdClaim = User.Claims.FirstOrDefault(c => c.Type == "ClientId");
            int clientId = int.Parse(clientIdClaim.Value);

            string query = "INSERT INTO SupportTickets (ClientId, Topic, Question) VALUES (@clientId, @topic, @question)";
            _dbHelper.ExecuteNonQuery(query, new[] {
        new SqlParameter("@clientId", clientId),
        new SqlParameter("@topic", topic),
        new SqlParameter("@question", question)
    });

            TempData["SuccessMessage"] = "Ваш вопрос успешно отправлен в службу поддержки.";
            return RedirectToAction("Support");
        }

    }
}