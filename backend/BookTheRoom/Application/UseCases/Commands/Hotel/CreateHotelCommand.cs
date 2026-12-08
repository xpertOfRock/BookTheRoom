using Application.UseCases.Abstractions;

namespace Application.UseCases.Commands.Hotel
{
    public class CreateHotelCommand : ICommand<IResult>
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public int Rating { get; set; }
        public List<HotelServiceItem> Services { get; set; }

        public Address Address { get; set; }
        public List<string>? Images { get; set; }

        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        public CreateHotelCommand(CreateHotelRequest request)
        {
            Name = request.Name;
            Description = request.Description;
            Rating = request.Rating;
            Services = request.Services ?? [];
            Address = request.Address;
            Images = request.Images;
            Latitude = request.Latitude;
            Longitude = request.Longitude;
        }
    }
}
