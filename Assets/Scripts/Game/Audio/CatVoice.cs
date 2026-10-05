using UnityEngine;

/// A cat's sounds (Kerzoven's "Cat Purr &amp; Meow" and "Cat Flapping Ears", CC0). A wild cat waiting to be found meows
/// now and then, softly, and now and then flaps its ears; a rescued cat asleep in the ship purrs. All of it is in the
/// world and heard by its rules: a cat on an airless moon is silent, and the sleeping cats are heard in the cabin's air
/// (through an open hatch a little, and not at all once the cabin is open to vacuum). Added by CatRescue.
public class CatVoice : MonoBehaviour
{
	private const string Folder = "Sounds/Cats/";
	private static readonly string[] Meows = { "cat_softmew", "cat_mewfood", "cat_mewpurr2" };
	private const string EarFlap = "cat_flap_ears";
	private const string SleepyPurr = "cat_purrsleepy_loop";
	private const string Greeting = "cat_mewpurr";

	/// A meow carries a little way; a purr is heard only close by
	private const float MeowRange = 30;
	private const float FlapRange = 6;
	private const float PurrRange = 4;

	[Tooltip("Asleep in the ship, purring; otherwise wild, meowing now and then")]
	public bool asleep;

	private Rigidbody _body;
	private float _nextMeow;
	private float _nextFlap;

	/// The rescued cat's hello, where it was found (it's gone from there the same moment)
	/// A hidden cat heard through the telescope (CatRescue): one of the meows, for the one at the eyepiece only
	public static void HeardThroughTelescope()
	{
		GameAudio.Play2D(GameAudio.Clip(Folder + Meows[Random.Range(0, Meows.Length)]), SoundChannel.Animals, 0.7f);
	}

	public static void Rescued(Transform cat)
	{
		if (!cat)
		{
			return;
		}
		GameSounds.CatRescued();
		GameAudio.Play(GameAudio.Clip(Folder + Greeting), GameAudio.PhysicsPoint(cat), SoundChannel.Animals, 0.8f,
			null, null, MeowRange, Random.Range(0.95f, 1.05f));
	}

	private void Start()
	{
		_body = GetComponentInParent<Rigidbody>();
		if (asleep)
		{
			// Each a little different, and out of step with the others
			AudioEmitter purr = AudioEmitter.Create(gameObject, GameAudio.Clip(Folder + SleepyPurr), SoundChannel.Animals, 0.35f, PurrRange);
			purr.pitch = Random.Range(0.9f, 1.1f);
			purr.randomStart = true;
			return;
		}

		_nextMeow = Time.time + Random.Range(3f, 20f);
		_nextFlap = Time.time + Random.Range(10f, 40f);
	}

	private void Update()
	{
		// Game time: the cats are quiet under the pause menu
		if (asleep)
		{
			return;
		}
		float now = Time.time;
		if (now >= _nextMeow)
		{
			_nextMeow = now + Random.Range(12f, 35f);
			Say(Meows[Random.Range(0, Meows.Length)], 0.55f, MeowRange);
		}

		if (now >= _nextFlap)
		{
			_nextFlap = now + Random.Range(15f, 45f);
			Say(EarFlap, 0.35f, FlapRange);
		}
	}

	private void Say(string clip, float volume, float range)
	{
		// Wild cats aren't carried through the ground: in vacuum they're silent, however close
		GameAudio.Play(GameAudio.Clip(Folder + clip), GameAudio.PhysicsPoint(transform, _body), SoundChannel.Animals, volume,
			null, transform, range, Random.Range(0.92f, 1.08f));
	}
}
