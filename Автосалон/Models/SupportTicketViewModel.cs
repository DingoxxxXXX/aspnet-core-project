using System;

namespace Автосалон.Models
{
    public class SupportTicketViewModel
    {
        public int Id { get; set; }
        public string Topic { get; set; }
        public string Question { get; set; }
        public string Answer { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; }
    }
}