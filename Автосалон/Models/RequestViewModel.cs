using System;

namespace Автосалон.Models
{
    public class RequestViewModel
    {
        public int Id { get; set; }
        public string ClientName { get; set; }
        public string Phone { get; set; }
        public string CarInfo { get; set; }
        public string RequestType { get; set; }
        public DateTime RequestDate { get; set; }
        public string Status { get; set; }
    }
}