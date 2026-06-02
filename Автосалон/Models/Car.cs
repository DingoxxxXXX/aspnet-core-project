using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Автосалон.Models
{
    public class Car
    {
        [Required(ErrorMessage = "VIN обязателен")]
        [StringLength(17, MinimumLength = 10, ErrorMessage = "VIN должен быть от 10 до 17 символов")]
        public string VIN { get; set; }

        [Required(ErrorMessage = "Укажите марку")]
        public string Mark { get; set; }

        [Required(ErrorMessage = "Укажите модель")]
        public string Model { get; set; }

        [Range(1900, 2026, ErrorMessage = "Некорректный год")]
        public int Year { get; set; }

        [Required(ErrorMessage = "Выберите тип кузова")]
        public string BodyType { get; set; }

        [Range(0.01, 10000000, ErrorMessage = "Цена должна быть положительной")]
        public decimal Price { get; set; }

        [Required(ErrorMessage = "Выберите статус")]
        public string Status { get; set; }

        public string MainPhotoBase64 { get; set; }
        public List<string> AllPhotosBase64 { get; set; } = new List<string>();
    }
}