using Api.Contracts.Hotel;
using Core.Enums;
using Core.TasksResults;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.UseCases.Commands.Hotel;
using Application.UseCases.Queries.Hotel;


namespace Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class HotelController : ControllerBase
    {
        private readonly ISender _sender;
        private readonly IPhotoService _photoService;
        public HotelController(
            ISender sender,
            IPhotoService photoService)
        {
            _sender = sender;
            _photoService = photoService;
        }

        [HttpGet]        
        [AllowAnonymous]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> GetAll([FromQuery] GetHotelsRequest request)
        {
            var result = await _sender.Send(new GetHotelsQuery(request));
            var page = result.Hotels;

            var hotelsDTO = page.Items.Select(h =>
                new HotelsDTO
                (
                    h.Id,
                    h.Name,
                    h.Preview ?? "No Image",
                    h.Rating,
                    h.Address.ToString(true),
                    h.UserScore is double score ? (float)score : -1f,
                    h.Services.Select(s => s.ToString()).ToList()
                )
            ).ToList();

            return Ok(new GetHotelsResponse(hotelsDTO, page.Page, page.PageSize, page.TotalCount, page.TotalPages, result.Countries));
        }

        [HttpGet("{id}")]
        [AllowAnonymous]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> Get(int id)
        {
            var hotel = await _sender.Send(new GetHotelQuery(id));

            if (hotel is null)
            {
                return NotFound($"Hotel with ID: {id} doesn't exist.");
            }

            var hotelDTO = new HotelDTO(
                hotel.Id,
                hotel.Name,
                hotel.Description,
                hotel.Address.ToString(),
                Address.AsJson(hotel.Address),
                hotel.Rating,

                hotel.Comments != null && hotel.Comments.Any()
                        ? hotel.Comments
                            .Where(c => c.UserScore != null && c.UserScore > 0)
                            .Average(c => c.UserScore)
                        : -1f,

                hotel.Images != null && hotel.Images.Any()
                    ? hotel.Images
                    : new List<string> { "" },

                hotel.Comments ?? new List<Comment>(),

                (hotel.Services ?? [])
                    .OrderBy(s => s.Type)
                    .Select(s => new ServiceDTO(s.Type.ToString(), s.Price, s.Description))
                    .ToList(),

                hotel.Latitude,
                hotel.Longitude
                );

            return Ok(hotelDTO);
        }

        [HttpPost]
        [Authorize(Roles = UserRole.Admin)]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Post([FromForm] CreateHotelForm form)
        {
            if (form.Images is not null && form.Images.Any() && form.Images.Count > 20)
            {
                return BadRequest("You cannot add more than 20 files.");
            }

            if (!TryReadServices(form.Services, out var services, out var servicesError))
            {
                return BadRequest(servicesError);
            }

            var images = new List<string>();           

            if (form.Images is not null && form.Images.Any())
            {
                foreach (var file in form.Images)
                {
                    using var stream = file.OpenReadStream();
                    var resultForList = await _photoService.AddPhotoAsync(file.Name, stream);
                    images.Add(resultForList.Url.ToString());
                }
            }

            var request = new CreateHotelRequest
            (
                form.Name,
                form.Description,
                form.Rating,
                services,
                new Address
                (
                    form.Country ?? "",
                    form.State ?? "",
                    form.City ?? "",
                    form.Street ?? "",
                    form.PostalCode ?? ""
                ),
                images,
                form.Latitude,
                form.Longitude
            );

            var result = await _sender.Send(new CreateHotelCommand(request));

            if (!result.IsSuccess)
            {
                foreach (var image in images)
                {
                    await _photoService.DeletePhotoAsync(image);
                }
                return BadRequest(result);
            }

            return Ok(result);
        }

        [HttpPut("{id}")]
        [Authorize(Roles = UserRole.Admin)]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Put(int id, [FromForm] UpdateHotelForm form)
        {
            if (form.Images is not null && form.Images.Any() && form.Images.Count > 20)
            {
                return BadRequest("You cannot add more than 20 files.");
            }

            if (!TryReadServices(form.Services, out var services, out var servicesError))
            {
                return BadRequest(servicesError);
            }

            var images = new List<string>();
            

            if (form.Images is not null && form.Images.Any())
            {               
                foreach (var file in form.Images)
                {
                    using var stream = file.OpenReadStream();
                    var resultForList = await _photoService.AddPhotoAsync(file.Name, stream);
                    images.Add(resultForList.Url.ToString());                
                }
            }

            var request = new UpdateHotelRequest
            (
                form.Name,
                form.Description,
                form.Rating,
                services,
                new Address
                (
                    form.Country ?? "",
                    form.State ?? "",
                    form.City ?? "",
                    form.Street ?? "",
                    form.PostalCode ?? ""
                ),
                images.Any() 
                    ? images 
                    : null,
                form.Latitude,
                form.Longitude
            );            

            var result = await _sender.Send(new UpdateHotelCommand(id, request));

            if (!result.IsSuccess)
            {
                foreach (var image in images)
                {
                    await _photoService.DeletePhotoAsync(image);
                }
                return BadRequest(result);
            }

            return Ok(result);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = UserRole.Admin)]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _sender.Send(new DeleteHotelCommand(id));

            // 409 when the hotel/room still has active bookings.
            if (result is Fail { Status: ErrorStatuses.ConflictError }) return Conflict(result);

            return result.IsSuccess ? Ok(result) : BadRequest(result);
        }

        private static readonly JsonSerializerOptions ServicesJson = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        /// <summary>Reads the JSON list of services sent in a multipart form. Empty or missing means "no services".</summary>
        private static bool TryReadServices(string? json, out List<HotelServiceItem> services, out string? error)
        {
            services = [];
            error = null;

            if (string.IsNullOrWhiteSpace(json)) return true;

            try
            {
                services = JsonSerializer.Deserialize<List<HotelServiceItem>>(json, ServicesJson) ?? [];
                return true;
            }
            catch (JsonException)
            {
                error = "Services must be a JSON array like [{\"type\":\"Pool\",\"price\":0}] with known service types.";
                return false;
            }
        }
    }
}
