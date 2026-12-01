using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Model
{
	public class DocumentKeywordSearchResult
	{
		//GOTCHA: Any changes to this model should cause the version to change
		public static string ModelVersion = "V1";
		[JsonProperty("files")]
		public List<DocumentKeywordSearchFile> Files { get; set; }
	}

	public class DocumentKeywordSearchFile
	{
		[JsonProperty("fileObjectId")]
		public Guid? FileObjectId { get; set; }
		[JsonProperty("keywords")]
		public List<DocumentKeywordSearchKeyword> Keywords { get; set; }
		[JsonProperty("error")]
		public string Error { get; set; }
	}

	public class DocumentKeywordSearchKeyword
	{
		[JsonProperty("keyword")]
		public string Keyword { get; set; }
		[JsonProperty("score")]
		public decimal? Score { get; set; }
	}
}
