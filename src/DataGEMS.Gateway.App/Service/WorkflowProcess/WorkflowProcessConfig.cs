using DataGEMS.Gateway.App.Common;

namespace DataGEMS.Gateway.App.Service.WorkflowProcess
{
	public class WorkflowProcessConfig
	{
		public List<WorkflowProcessConfigItem> Items { get; set; }

		public class WorkflowProcessConfigItem
		{
			public Guid Id { get; set; }
			public WorkflowProcessKind Kind { get; set; }
			public string KindName => Kind.ToString(); //No builder maps Kind
			public string Name { get; set; }
			public string Description { get; set; }
			public List<WorkflowProcessConfigItemStep> Steps { get; set; }

			public class WorkflowProcessConfigItemStep
			{
				public Guid Id { get; set; }
				public WorkflowDefinitionKind Kind { get; set; }
				public string KindName => Kind.ToString(); //No builder maps Kind
				public int Order { get; set; }
				public string TaskId { get; set; }
				/// <summary>
				/// Optional. The dataset metadata fields (named as in the DAG parameters) that this step depends on.
				/// When set, the step is marked as skipped if none of them changed. When null, the step always runs.
				/// </summary>
				public List<string> TriggerFields { get; set; }
			}
		}
	}
}
