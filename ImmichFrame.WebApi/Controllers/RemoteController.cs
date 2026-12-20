using ImmichFrame.Core.Api;
using ImmichFrame.Core.Exceptions;
using ImmichFrame.Core.Interfaces;
using ImmichFrame.Core.Helpers;
using ImmichFrame.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImmichFrame.WebApi.Controllers
{
    /// <summary>Phone remote: frames report state and pick up commands; phones send commands.</summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class RemoteController : ControllerBase
    {
        private readonly RemoteHub _hub;
        private readonly IImmichFrameLogic _logic;

        public RemoteController(RemoteHub hub, IImmichFrameLogic logic)
        {
            _hub = hub;
            _logic = logic;
        }

        /// <summary>Called by a frame every few seconds. Returns commands waiting for it.</summary>
        [HttpPost("Report", Name = "RemoteReport")]
        public IReadOnlyList<RemoteCommand> Report([FromBody] FrameReport report, string clientIdentifier = "")
        {
            var id = clientIdentifier.SanitizeString();
            if (string.IsNullOrEmpty(id)) return [];
            return _hub.Report(id, report);
        }

        [HttpGet("Frames", Name = "RemoteFrames")]
        public IEnumerable<FrameInfo> Frames() => _hub.Frames();

        [HttpPost("Frames/{frameId}/Command", Name = "RemoteCommand")]
        public IActionResult Command(string frameId, string action, double? value = null)
        {
            return _hub.Enqueue(frameId.SanitizeString(), action, value) ? Ok() : BadRequest("Unknown command");
        }

        [HttpPost("Frames/{frameId}/Name", Name = "RemoteRename")]
        public IActionResult Rename(string frameId, string name)
        {
            _hub.Rename(frameId.SanitizeString(), name ?? "");
            return Ok();
        }

        [HttpPost("Favorite", Name = "RemoteFavorite")]
        public async Task<IActionResult> Favorite(Guid assetId, bool favorite = true)
        {
            try
            {
                await _logic.SetFavorite(assetId, favorite);
                return Ok();
            }
            catch (ApiException ex)
            {
                return StatusCode(ex.StatusCode == 403 ? 403 : 502, "Immich refused the change");
            }
        }

        public class FamilyPerson
        {
            public required Guid Id { get; set; }
            public required string Name { get; set; }
            public DateTimeOffset? BirthDate { get; set; }
        }

        [HttpGet("People", Name = "RemotePeople")]
        public async Task<IEnumerable<FamilyPerson>> People()
        {
            var people = await _logic.GetPeople();
            return people.Select(p => new FamilyPerson
            {
                Id = Guid.Parse(p.Id.ToString()),
                Name = p.Name,
                BirthDate = p.BirthDate
            });
        }

        [HttpGet("People/{id}/Thumbnail", Name = "RemotePersonThumbnail")]
        [Produces("image/jpeg", "image/png", "image/webp")]
        public async Task<IActionResult> PersonThumbnail(Guid id)
        {
            try
            {
                var thumb = await _logic.GetPersonThumbnail(id);
                if (thumb.Owner != null) HttpContext.Response.RegisterForDispose(thumb.Owner);
                Response.Headers["Cache-Control"] = "public, max-age=86400";
                return File(thumb.FileStream, thumb.ContentType);
            }
            catch (Exception ex) when (ex is ApiException or AssetNotFoundException)
            {
                return NotFound();
            }
        }
    }
}
