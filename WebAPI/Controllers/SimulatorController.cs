using System.Collections.Generic;
using System.Linq;
using DataModel;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers
{
	[Route("api/[controller]")]
	[ApiController]
	public class SimulatorController : ControllerBase
	{
		static readonly List<ProcessStatusEvent> Stamps = new List<ProcessStatusEvent>();
		static readonly object Lock = new object();

		[HttpGet]
		public IEnumerable<ProcessStatusEvent> Get()
		{
			lock (Lock)
				return Stamps.ToArray();
		}

		[HttpGet("latest")]
		public ActionResult<ProcessStatusEvent> GetLatest()
		{
			lock (Lock)
			{
				if (Stamps.Count == 0)
					return NotFound();
				return Stamps[Stamps.Count - 1];
			}
		}

		[HttpPost]
		public void Post([FromBody] ProcessStatusEvent value)
		{
			if (value == null)
				return;
			lock (Lock)
			{
				Stamps.Add(value);
				if (Stamps.Count > 500)
					Stamps.RemoveAt(0);
			}
		}
	}
}
