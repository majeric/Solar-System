namespace GeometryNodes
{
	/// Writes a field into a named attribute of the chosen domain, so later nodes (or the output) can read it
	[GeoNode("Attribute/Store Named Attribute")]
	public class StoreNamedAttributeNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color");
			SettingDomain();
			InGeometry();
			InSelection();
			InString("Name", "value");
			In("Value", ValueKind.Float);
			OutGeometry();
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("Value").Kind = kind;
			Input("Value").Default = Field.Default(kind).Constant;
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var domain = ctx.SettingDomain();
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			var name = ctx.String("Name");
			var set = g.Attributes(domain);
			if (set != null && !string.IsNullOrEmpty(name))
			{
				var fc = new FieldContext(g, domain, set.Count);
				var sel = ctx.Field("Selection").Bools(fc);
				var fresh = ctx.Field("Value").ToAttribute(fc, kind);
				var existing = set.Get(name);
				if (existing != null && existing.Kind == kind)
				{
					for (var i = 0; i < sel.Length; i++)
					{
						if (sel[i])
						{
							existing.Data.SetValue(fresh.Data.GetValue(i), i);
						}
					}
				}
				else
				{
					if (existing != null)
					{
						var converted = Conv.To(kind, existing.Data);
						for (var i = 0; i < sel.Length; i++)
						{
							if (!sel[i])
							{
								fresh.Data.SetValue(converted.GetValue(i), i);
							}
						}
					}

					set.Set(name, fresh);
				}
			}

			ctx.Set("Geometry", g);
		}
	}
}
