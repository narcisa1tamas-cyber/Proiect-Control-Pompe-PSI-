using DataModel;
using Newtonsoft.Json;

namespace Communicator
{
	public static class StatusSerializer
	{
		public static string ToJson(ProcessStatusEvent status)
		{
			return JsonConvert.SerializeObject(status);
		}

		public static ProcessStatusEvent FromJson(string json)
		{
			return JsonConvert.DeserializeObject<ProcessStatusEvent>(json);
		}
	}
}
