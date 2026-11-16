namespace GeometryNodes
{
	/// The package's node types, registered the first time NodeRegistry is used. A new node gets a line here (its
	/// menu path comes from its GeoNode attribute); a game registers its own with NodeRegistry.Register.
	public static class CoreNodes
	{
		public static void Register(NodeModule m)
		{
			m.Add(() => new CaptureAttributeNode());
			m.Add(() => new RemoveNamedAttributeNode());
			m.Add(() => new StoreNamedAttributeNode());

			m.Add(() => new CurveCircleNode());
			m.Add(() => new CurveFromPointsNode());
			m.Add(() => new CurveIntersectionsNode());
			m.Add(() => new CurveLengthNode());
			m.Add(() => new CurveLineNode());
			m.Add(() => new CurveSpiralNode());
			m.Add(() => new CurveToMeshNode());
			m.Add(() => new CurveToPointsNode());
			m.Add(() => new FillCurveNode());
			m.Add(() => new FilletCurveNode());
			m.Add(() => new OffsetCurveNode());
			m.Add(() => new PointsToCurveNode());
			m.Add(() => new QuadraticBezierNode());
			m.Add(() => new QuadrilateralNode());
			m.Add(() => new ResampleCurveNode());
			m.Add(() => new ReverseCurveNode());
			m.Add(() => new SampleCurveNode());
			m.Add(() => new SetCurveRadiusNode());
			m.Add(() => new TrimCurveNode());

			m.Add(() => new AnchorNode());
			m.Add(() => new BoundingBoxNode());
			m.Add(() => new BoxColliderNode());
			m.Add(() => new CapsuleColliderNode());
			m.Add(() => new ConvexMeshColliderNode());
			m.Add(() => new CylinderColliderNode());
			m.Add(() => new DeleteGeometryNode());
			m.Add(() => new JoinGeometryNode());
			m.Add(() => new LevelOfDetailNode());
			m.Add(() => new MergeByDistanceNode());
			m.Add(() => new MeshColliderNode());
			m.Add(() => new NamedObjectNode());
			m.Add(() => new NonConvexMeshColliderNode());
			m.Add(() => new PointLightNode());
			m.Add(() => new SeparateGeometryNode());
			m.Add(() => new SetPositionNode());
			m.Add(() => new SphereColliderNode());
			m.Add(() => new TerrainColliderNode());
			m.Add(() => new TransformNode());
			m.Add(() => new WheelColliderNode());

			m.Add(() => new ForEachRegionNode());
			m.Add(() => new GetContextNode());
			m.Add(() => new GroupInputNode());
			m.Add(() => new GroupOutputNode());
			m.Add(() => new NodeGroupNode());
			m.Add(() => new RepeatNode());
			m.Add(() => new SetContextNode());

			m.Add(() => new BooleanNode());
			m.Add(() => new CollectionInfoNode());
			m.Add(() => new ColorNode());
			m.Add(() => new CurveTangentNode());
			m.Add(() => new DomainSizeNode());
			m.Add(() => new IdNode());
			m.Add(() => new IndexNode());
			m.Add(() => new IntegerNode());
			m.Add(() => new NamedAttributeNode());
			m.Add(() => new NoiseTextureNode());
			m.Add(() => new NormalNode());
			m.Add(() => new ObjectInfoNode());
			m.Add(() => new PositionNode());
			m.Add(() => new RandomValueNode());
			m.Add(() => new RadiusNode());
			m.Add(() => new SceneTimeNode());
			m.Add(() => new SplineParameterNode());
			m.Add(() => new StringNode());
			m.Add(() => new ValueNode());
			m.Add(() => new ValueListNode());
			m.Add(() => new VectorNode());

			m.Add(() => new BevelNode());
			m.Add(() => new MeshBooleanNode());
			m.Add(() => new ConeNode());
			m.Add(() => new CubeNode());
			m.Add(() => new CylinderNode());
			m.Add(() => new DuplicateElementsNode());
			m.Add(() => new ExtrudeEdgesNode());
			m.Add(() => new ExtrudeFacesNode());
			m.Add(() => new FlipFacesNode());
			m.Add(() => new SeparateCoplanarFacesNode());
			m.Add(() => new GridNode());
			m.Add(() => new IcoSphereNode());
			m.Add(() => new InsetFacesNode());
			m.Add(() => new LatticeMastNode());
			m.Add(() => new MeshFromTextNode());
			m.Add(() => new MeshToPointsNode());
			m.Add(() => new MirrorNode());
			m.Add(() => new PointsNode());
			m.Add(() => new RevolveNode());
			m.Add(() => new ScaleFacesNode());
			m.Add(() => new SetColorNode());
			m.Add(() => new SetMaterialNode());
			m.Add(() => new SetShadeSmoothNode());
			m.Add(() => new SubdivideMeshNode());
			m.Add(() => new SubdivisionSurfaceNode());
			m.Add(() => new TriangulateNode());
			m.Add(() => new UvSphereNode());

			m.Add(() => new JaggedSkirtNode());
			m.Add(() => new LeafletsNode());
			m.Add(() => new TreeNode());

			m.Add(() => new DistributePointsOnFacesNode());
			m.Add(() => new GeometryToPointsNode());
			m.Add(() => new HeroScoreNode());
			m.Add(() => new InstanceOnPointsNode());
			m.Add(() => new PickHeroesNode());
			m.Add(() => new RealizeInstancesNode());
			m.Add(() => new RowsOnRevolveNode());
			m.Add(() => new SplitToInstancesNode());
			m.Add(() => new TransformInstancesNode());

			m.Add(() => new FootprintExclusionNode());
			m.Add(() => new GridRegionsNode());
			m.Add(() => new InsideRegionNode());
			m.Add(() => new LloydRelaxNode());
			m.Add(() => new SplitLotsNode());
			m.Add(() => new VoronoiRegionsNode());

			m.Add(() => new GeometryProximityNode());
			m.Add(() => new PhysicsRaycastNode());
			m.Add(() => new PlanetUpNode());
			m.Add(() => new RaycastNode());
			m.Add(() => new SampleIndexNode());
			m.Add(() => new SampleNearestNode());

			m.Add(() => new HeightfieldNode());
			m.Add(() => new SlopeNode());

			m.Add(() => new AlignRotationToVectorNode());
			m.Add(() => new AttributeStatisticNode());
			m.Add(() => new BooleanMathNode());
			m.Add(() => new ClampNode());
			m.Add(() => new ColorRampNode());
			m.Add(() => new CombineXyzNode());
			m.Add(() => new CompareNode());
			m.Add(() => new FloatToIntegerNode());
			m.Add(() => new MapRangeNode());
			m.Add(() => new MathNode());
			m.Add(() => new MixNode());
			m.Add(() => new RerouteNode());
			m.Add(() => new RotateEulerNode());
			m.Add(() => new SeparateXyzNode());
			m.Add(() => new SwitchNode());
			m.Add(() => new VectorMathNode());
			m.Add(() => new VectorRotateNode());
		}
	}
}
