using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using HercWorks.Core.Data.File;
using HercWorks.Core.Io.Transform;

namespace HercWorks.Query;

/// <summary>
/// Searches the retail missions. Every file is parsed by HercWorks.Core; see <see cref="RetailData"/>
/// for what is read from where.
/// </summary>
internal static class Program {
	/// <summary>ES2's campaign flags (docs/retail/shell/campaign-loop.md#the-campaign-flag-array-is-the-msn-condition-store).</summary>
	private const int Es2FlagCount = 1000;

	/// <summary>ES1's shell flags (docs/es1/formats/msn-mission-file.md#the-flags).</summary>
	private const int Es1FlagCount = 100;

	private const string Usage = """
		HercWorks.Query — search the retail .MSN missions, chassis records, STRINGS0.STR and ES1 cockpit layouts of an
		Earthsiege 2 or a Metaltech: Earthsiege (ES1) install. The install is ES1's when its root holds GO.EXE, else ES2's.
		Rows are numbered in each game's own order: ES2's #1-#17, ES1's 1-11.

		Both games:
		  structures --type <index|name>   base records of a BASES.DAT type: ES2's row #14, ES1's row 10
		  mechs      --type <index|name>   mech records of a MECHS.NAM type: ES2's row #12, ES1's row 8
		  flyers     --type <index|name>   flyer records of a FLYERS.NAM type: ES2's row #13, ES1's row 9
		  types structures|mechs|flyers    list a roster's type table
		  missions                         every mission's record count per row: ES2's rows #1, #12, #13,
		                                   #14, #16 and its .ENG; all eleven of ES1's, and which files are
		                                   in the other layout
		  patches [<mission>...]           every row #2 header patch, of every mission or of those named:
		                                   its condition and ten header words; ES1's with its theater
		                                   (word 0) and zone (word 1), and an other-layout file's own words
		  orders [<mission>...]            ES2: every row #16 group's row #15 orders, of every mission or
		                                   of those named: verb, formation, point, route, subject and the
		                                   action that ends each. ES1: every row 11 group's order (0x32),
		                                   formation (0x30), member kind (0x2e), side word, target and
		                                   action with its verbs, after a census of the order values
		  conditions [<mission>...]        every row #1 condition, of every mission or of those named:
		                                   the test, draw or random table, its chain, and what it gates
		  repeats [<mission>...]           every GUID two or more unconditioned records carry in ES2's
		                                   rows #3, #6, #7, #8 or #9 or ES1's rows 3 to 6, where the last
		                                   replaces the rest; and every GUID two or more records carry in
		                                   ES2's rows #10 to #16, where later ones overlay the fields they
		                                   set, each with their conditions and whether they differ
		  census                           every entry of every archive in the install's VOL folder
		                                   through the HercWorks reader bound to it, written back and
		                                   compared: per archive and type, how many round-trip, parse,
		                                   fail or have no reader, then each failure's cursor offset
		  vol [<archive>...] [--name <p>]  every entry of the install's VOL folder archives, or of those
		                                   named: its archive, folder, name and size
		  snc [--name <p>]                 every simulator lip-sync script (.SNC) in the archives, as
		                                   (frame:delta) pairs: how many open on frame 0, hold a delta of
		                                   0 or a 0xff byte, and the frame and delta ranges; the entries
		                                   the reader refuses, as ES1's shell scripts, listed apart
		  faces [--name <p>]               every .DTS model and .DGS shape library in the archives: its
		                                   faces by poly type and the four flags of the surface each names
		                                   (front fill and line, back fill and line), with the corner counts
		                                   and the values on each of the four
		  shades                           every dat\SHADES.DAT in the archives, each type tag's {ramp, column}
		                                   pairs and how many ramps they name; and every .DPL palette's shade
		                                   ramps: how many, the empty ones, and each that is not a consecutive
		                                   ascending run of indices, with its entries
		  dpl <palette> [<palette>...]     .DPL palettes in the archives, named as name or folder\name
		                                   (.DPL optional), prefixed archive: for one archive's copy: the
		                                   first set against each of the others, the entries in which
		                                   they differ with both colors; one named alone, every entry
		  bin <file> [<line>...]           the lines of a .BIN string table, or of ES1's *_TEXT.BIN
		                                   talking-head text, in any of those archives,
		                                   named as name or folder\name (.BIN optional): every line, or
		                                   the lines named, in decimal or 0x hex, each with its index
		  chassis [--field <name|offset>]  every chassis' dat\<name>.DAT type record, in MECHS.NAM order:
		                                   with --field, each chassis' value of that field in decimal
		                                   and hex; without, the record's fields with their offsets and
		                                   types. ES2's records are 216 bytes, ES1's 192. --type picks
		                                   the chassis (default all)
		  strings [--name <file>] [--group <n>]
		                                   the install's STRINGS0.STR, or with --name another table of
		                                   the simulator's str folder (PILOTS), or folder\name (stf\SOUNDS): its groups and their entry counts;
		                                   with --group, that group's entries, each with its text's
		                                   length and its attribute bytes
		  flag <n> [<n>...]                every record testing or writing each campaign flag named.
		                                   ES2 (0-999): row #1 tests, and writes by rows #2, #10, #12-#14,
		                                   #16 and #17. ES1 (0-99): row 1 tests and the .ENG's choice
		                                   pieces, and writes by the out-of-action pairs of rows 8-11
		                                   and the actions' pairs of row 7, each action with the records
		                                   naming it and its trigger areas' shape, place and distance
		                                   from the squad's start
		  values --row N --field X [<mission>...]
		                                   how many records of row N (ES2's #1, #3, #4, #6-#17, ES1's 1-11), of
		                                   every mission or of those named, carry each value of field X, most
		                                   first, and how many missions hold one; raw, no condition applied
		  lint [<mission>...]              the mission check over every mission's .MSN and .ENG, or those
		                                   named, every version at once: refs to records the mission does
		                                   not have, records DBSIM never reads, shapes it faults on,
		                                   rosters and text past what it holds; with --generated, over the
		                                   script.dat each mission's load writes instead, every campaign
		                                   flag zero and every roll 0
		                                   ES1: over every mission's .MSN, and no --generated

		ES2 only (over an ES1 install each prints one line saying why, and exits 0):
		  actions [<mission>...]           every row #10 action of every mission, or of those named:
		                                   its trigger subject, areas, verb, the records firing it and
		                                   the groups waiting on it
		  formations [<mission>...]        every row #16 structure group record, of every mission or of
		                                   those named, by its BFORMS.DAT formation: whether it lays a
		                                   pad, and the type in each member slot; raw, as records reads
		                                   them
		  routes [<mission>...]            every row #8 route, of every mission or of those named: its
		                                   waypoints' coordinates and leg lengths, whether it closes on
		                                   itself, and the group orders and objectives naming it
		  objectives [<mission>...]        every row #17 objective, of every mission or of those named:
		                                   mandatory or failure, condition, subject, route, failure
		                                   text and counter writes
		  text <mission>... [--ids LO-HI]  the named missions' .ENG text records in file order, each with
		                                   its decoded condition; a later record of an id replaces the
		                                   line when its condition holds
		  records <mission> [--row N]      the mission's .MSN records as read, row by row in file order, each
		                                   with its index in the row and its named fields; raw: no condition
		                                   applied, no option picked, no repeated GUID merged
		  header <mission>                 the mission's row #2 records as read, beside the script.dat
		                                   header its load writes with every campaign flag zero and every
		                                   roll 0

		ES1 only (over an ES2 install it prints one line saying why, and exits 0):
		  gau [--block <name|offset>]      every chassis' gau\<name>.GAU cockpit layout, in MECHS.NAM
		                                   order: with --block, each chassis' int32 of that member, or
		                                   from that file offset to the end of the member it falls in,
		                                   with each int32's offset; without, the layout's members with
		                                   their offsets and lengths. The values are the layout as
		                                   Gau_Load leaves it, after its origin add, which is what the
		                                   simulator draws with; --as-read gives the file's own. --type
		                                   picks the chassis (default all)
		  menu [<n>...]                    every shell menu's dlg\MENU<n>.DLG records, or those of the
		                                   menus named: kind, style, key, id and rect, each beside the
		                                   line of eng\MENU<n>.BIN its position reads; a menu with a
		                                   .BIN and no .DLG is listed with its lines

		Options:
		  --install <dir>   the install to read (default: the nearest ES2\ folder above the working
		                    directory; name an ES1 install to read ES1's). ZONES.VOL and SIMVOL0.VOL are
		                    read from <dir>\VOL, or from the VOL folder of the directory <dir>\DATA\drive.cfg
		                    names.
		  --msn <file>      ES2: also read this loose .MSN, and the .ENG beside it, as a mission named by
		                    its file name: a custom mission (--msn ES2\MSN\SHOWDOWN.MSN); repeatable.
		                    Every query that reads all missions then counts it too
		  --against <dir>   census: count the entries whose folder, name and bytes match an entry of
		                    this install's archives
		  --variants        decode the condition on each conditioned record ("flag 625 > 0")
		  --route-switch    orders, ES2: list only groups with a later order naming a route other than
		                    slot 0's
		  --with-point      orders, ES2: list only groups with an order that names a row #6 point
		  --generated       lint: check the script.dat each load writes, not the .MSN
		  --name <p>        vol, snc, faces: only entries whose name or folder\name matches: a * and ? wildcard
		                    against the whole, else a substring, ignoring case (--name death,
		                    --name dpl\*.dpl)
		  --ids LO-HI       text: list only the records whose id is in this range (--ids 200-204);
		                    routes: only the routes whose GUID is in it
		  --row N           records: list only row #N, 1-17; values: the row to count
		  --field X         values: a property of the row's record type, any case (--field TypeIndex); an
		                    array takes an element index (--field OrderRefs[0]), and without one each
		                    whole array is a value. An unknown field lists the row's fields.
		                    chassis: a record field, by name (whole, then prefix) or by record offset
		                    (0x52, 82). An offset that starts no field prints the word stored there
		                    and names the field it falls in. Record offset N is the exe's type-record
		                    offset N+2, in both games.
		  --block <b>       gau: a layout member, by name (whole, then prefix) or by file offset, a
		                    multiple of 4 (1104, 0x450)
		  --ints <n|LO-HI>  gau: n int32 from the block's start, or its int32 LO to HI (--ints 0x10-0x11)
		  --as-read         gau: the file's int32 as read, before Gau_Load's origin add
		  --group <n>       strings: the group to list, by its index in the file
		  --non-squad       values: leave out the player's squad: row #16's group 0 and every later
		                    record with its GUID, the row #12 records those name and the templates
		                    their random table keys pick; row #15 keeps the orders a group outside it names
		  --kind K          values: mech, flyer or structure — row #16 groups naming a member of that
		                    member kind, row #15 orders such a group names
		  --where F=V       values: count only the records whose field F (as --field names it) prints
		  --where F!=V      as V, or does not; repeatable, all must hold (--where TypeIndex!=-1)
		  --json            print the raw result as JSON

		A type is a decimal or 0x-hex index, a name matched whole and then as a prefix, or all
		(--type TRANSPORT, --type 0x22, --type 34, --type all).
		""";

	public static int Main(string[] args) {
		try {
			return Run(args, Console.Out);
		} catch (Exception ex) when (ex is IOException or InvalidDataException) {
			Console.Error.WriteLine(ex.Message);
			return 1;
		}
	}

	internal static int Run(string[] args, TextWriter output) {
		string? install = null, type = null, against = null, ids = null, rowOption = null, field = null, kindOption = null,
			block = null, ints = null, group = null, name = null;
		bool json = false, variants = false, routeSwitch = false, withPoint = false, asRead = false, nonSquad = false,
			generated = false;
		var positional = new List<string>();
		var where = new List<string>();
		var missionFiles = new List<string>();
		for (int i = 0; i < args.Length; i++) {
			switch (args[i].ToLowerInvariant()) {
				case "--install" when i + 1 < args.Length:
					install = args[++i];
					break;
				case "--msn" when i + 1 < args.Length:
					missionFiles.Add(args[++i]);
					break;
				case "--type" when i + 1 < args.Length:
					type = args[++i];
					break;
				case "--against" when i + 1 < args.Length:
					against = args[++i];
					break;
				case "--field" when i + 1 < args.Length:
					field = args[++i];
					break;
				case "--ids" when i + 1 < args.Length:
					ids = args[++i];
					break;
				case "--row" when i + 1 < args.Length:
					rowOption = args[++i];
					break;
				case "--kind" when i + 1 < args.Length:
					kindOption = args[++i];
					break;
				case "--where" when i + 1 < args.Length:
					where.Add(args[++i]);
					break;
				case "--non-squad":
					nonSquad = true;
					break;
				case "--block" when i + 1 < args.Length:
					block = args[++i];
					break;
				case "--ints" when i + 1 < args.Length:
					ints = args[++i];
					break;
				case "--group" when i + 1 < args.Length:
					group = args[++i];
					break;
				case "--name" when i + 1 < args.Length:
					name = args[++i];
					break;
				case "--as-read":
					asRead = true;
					break;
				case "--json":
					json = true;
					break;
				case "--variants":
					variants = true;
					break;
				case "--route-switch":
					routeSwitch = true;
					break;
				case "--with-point":
					withPoint = true;
					break;
				case "--generated":
					generated = true;
					break;
				case "-h" or "--help" or "/?":
					output.WriteLine(Usage);
					return 0;
				default:
					if (args[i].StartsWith("--")) {
						return Fail($"Unknown option {args[i]}, or it is missing its value.");
					}
					positional.Add(args[i]);
					break;
			}
		}

		if (positional.Count == 0) {
			output.WriteLine(Usage);
			return 2;
		}

		install ??= RetailData.FindDefaultInstall();
		if (install == null) {
			return Fail("No ES2\\VOL\\ZONES.VOL above the working directory; pass --install <dir>.");
		}

		string command = positional[0].ToLowerInvariant();
		if (command == "census") {
			var entries = Census.Run(install, against);
			if (json) {
				WriteJson(output, entries);
			} else {
				TextReport.Census(output, install, entries);
			}

			return 0;
		}

		if (command == "vol") {
			var archives = Census.Archives(install);
			var named = positional.Skip(1).Select(a => a.EndsWith(".VOL", StringComparison.OrdinalIgnoreCase) ? a : a + ".VOL").ToList();
			if (named.FirstOrDefault(a => !archives.Any(p => string.Equals(Path.GetFileName(p), a, StringComparison.OrdinalIgnoreCase))) is { } missing) {
				return Fail($"No {missing} in {install}\\{RetailData.ArchiveFolder}.");
			}

			var searched = named.Count == 0
				? archives
				: archives.Where(p => named.Contains(Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)).ToList();
			var rows = VolQuery.Run(searched, name);
			if (json) {
				WriteJson(output, rows);
			} else {
				VolQuery.Write(output, rows, searched.Count, name);
			}

			return 0;
		}

		if (command == "snc") {
			var report = SncQuery.Run(Census.Archives(install), name);
			if (json) {
				WriteJson(output, report);
			} else {
				SncQuery.Write(output, report);
			}

			return 0;
		}

		if (command == "faces") {
			var report = FacesQuery.Run(Census.Archives(install), name);
			if (json) {
				WriteJson(output, report);
			} else {
				FacesQuery.Write(output, report);
			}

			return 0;
		}

		if (command == "shades") {
			var report = ShadesQuery.Run(Census.Archives(install));
			if (json) {
				WriteJson(output, report);
			} else {
				ShadesQuery.Write(output, report);
			}

			return 0;
		}

		if (command == "dpl") {
			if (positional.Count < 2) {
				return Fail("dpl takes one or more .DPL palette names (dpl impact1 world1, dpl dpl\\world0).");
			}

			var report = DplQuery.Run(Census.Archives(install), positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, report);
			} else {
				DplQuery.Write(output, report);
			}

			return report.Base == null ? 1 : 0;
		}

		if (command == "bin") {
			if (positional.Count < 2) {
				return Fail("bin takes a .BIN file name (bin watext, bin eng\\filename.bin), then any line numbers.");
			}

			var indexes = new List<int>();
			foreach (string s in positional.Skip(2)) {
				if (BinQuery.ParseIndex(s) is not { } index) {
					return Fail($"bin takes line numbers in decimal or 0x hex (bin watext 0xbe 190); {s} is not one.");
				}

				indexes.Add(index);
			}

			var tables = BinQuery.Run(Census.Archives(install), positional[1], indexes);
			if (tables.Count == 0) {
				return Fail($"No {positional[1]} in the archives of {install}\\{RetailData.ArchiveFolder}.");
			}

			if (json) {
				WriteJson(output, tables);
			} else {
				BinQuery.Write(output, tables);
			}

			return 0;
		}

		var data = RetailData.Load(install, missionFiles);
		bool es1 = data.Game == RetailGame.Earthsiege1;
		if ((es1 ? Es2Only(command) : Es1Only(command)) is { } why) {
			output.WriteLine(why);
			return 0;
		}

		if (command == "flag") {
			int flagCount = es1 ? Es1FlagCount : Es2FlagCount;
			var flags = new List<short>();
			foreach (string s in positional.Skip(1)) {
				if (!short.TryParse(s, out short flag) || flag < 0 || flag >= flagCount) {
					return Fail($"flag takes flag indices, 0-{flagCount - 1}; {s} is not one.");
				}

				flags.Add(flag);
			}

			if (flags.Count == 0) {
				return Fail($"flag takes flag indices, 0-{flagCount - 1}.");
			}

			var results = flags.Select(f => es1 ? FlagQuery.RunEs1(data, f) : FlagQuery.Run(data, f)).ToList();
			if (json) {
				if (results.Count == 1) {
					WriteJson(output, results[0]);
				} else {
					WriteJson(output, results);
				}
			} else {
				for (int i = 0; i < results.Count; i++) {
					if (i > 0) {
						output.WriteLine();
					}

					TextReport.Flag(output, data, results[i]);
				}
			}

			return 0;
		}

		if (command == "chassis") {
			return Chassis(output, data, type, field, json);
		}

		if (command == "gau") {
			return Gau(output, data, type, block, ints, !asRead, json);
		}

		if (command == "strings") {
			return Strings(output, name == null ? data.SimStrings : RetailData.LoadSimStrings(install, name), name ?? "STRINGS0", group, json);
		}

		if (command == "menu") {
			var numbers = new List<int>();
			foreach (string n in positional.Skip(1)) {
				if (!int.TryParse(n, out int number)) {
					return Fail($"menu takes menu numbers (menu 1000); {n} is not one.");
				}

				numbers.Add(number);
			}

			List<MenuQueryMenu> menus;
			try {
				menus = MenuQuery.Run(data.InstallRoot, numbers);
			} catch (FileNotFoundException ex) {
				return Fail(ex.Message);
			}

			if (numbers.Where(n => menus.All(m => m.Number != n)).Select(n => (int?)n).FirstOrDefault() is { } missingMenu) {
				return Fail($"No menu {missingMenu}: the shell's archives have no dlg\\MENU{missingMenu}.DLG or eng\\MENU{missingMenu}.BIN.");
			}

			if (json) {
				WriteJson(output, menus);
			} else {
				MenuQuery.Write(output, menus);
			}

			return 0;
		}

		if (command == "missions" && es1) {
			var counts = data.Es1Missions.Select(m => new Es1MissionSummary(m.Name, m.OtherLayout, [
				m.File.Conditions.Length, m.File.HeaderPatches.Length, m.File.Points.Length, m.File.Headings.Length,
				m.File.WaypointGroups.Length, m.File.TriggerAreas.Length, m.File.Actions.Length, m.File.Mechs.Length,
				m.File.Flyers.Length, m.File.Bases.Length, m.File.Groups.Length])).ToList();
			if (json) {
				WriteJson(output, counts);
			} else {
				TextReport.Es1Missions(output, data, counts);
			}

			return 0;
		}

		if (command == "missions") {
			var rows = data.Missions.Select(m => new MissionSummary(m.Name, m.File.Conditions?.Length ?? 0,
				m.File.Mechs?.Length ?? 0, m.File.Flyers?.Length ?? 0, m.File.Bases?.Length ?? 0,
				m.File.Groups?.Length ?? 0, m.Text?.Strings?.Length)).ToList();
			if (json) {
				WriteJson(output, rows);
			} else {
				TextReport.Missions(output, data, rows);
			}

			return 0;
		}

		if (command is "actions" or "orders" or "formations" or "routes" or "objectives" or "conditions" or "text" or "lint" or "repeats"
				or "records" or "header" or "values" or "patches"
				&& positional.Skip(1).FirstOrDefault(n => !data.MissionNames.Contains(n, StringComparer.OrdinalIgnoreCase)) is { } unknown) {
			return Fail($"No mission is named {unknown}; `missions` lists them.");
		}

		if (command == "patches") {
			var patches = PatchQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, patches);
			} else {
				PatchQuery.Write(output, patches);
			}

			return 0;
		}

		short lowId = short.MinValue, highId = short.MaxValue;
		if (ids != null) {
			var bounds = ids.Split('-');
			if (bounds.Length != 2 || !short.TryParse(bounds[0], out lowId) || !short.TryParse(bounds[1], out highId)) {
				return Fail("--ids takes a range, LO-HI.");
			}
		}

		if (command is "records" or "header") {
			if (positional.Count != 2) {
				return Fail($"{command} takes one mission name.");
			}

			var mission = data.Missions.First(m => string.Equals(m.Name, positional[1], StringComparison.OrdinalIgnoreCase));
			if (command == "header") {
				var header = RecordQuery.Header(mission);
				if (json) {
					WriteJson(output, header);
				} else {
					RecordQuery.WriteHeader(output, header);
				}

				return 0;
			}

			int? rowNumber = null;
			if (rowOption != null) {
				if (!int.TryParse(rowOption, out int n) || n < 1 || n > RecordQuery.RowCount) {
					return Fail($"--row takes a row number, 1-{RecordQuery.RowCount}.");
				}

				rowNumber = n;
			}

			var records = RecordQuery.Records(mission, rowNumber);
			if (json) {
				WriteJson(output, records);
			} else {
				RecordQuery.WriteRecords(output, records);
			}

			return 0;
		}

		if (command == "values") {
			if (rowOption == null || !int.TryParse(rowOption, out int row) || field == null) {
				return Fail("values needs --row N and --field X.");
			}

			if (ValueQuery.Run(data, positional.Skip(1).ToList(), row, field, kindOption, nonSquad, where, out string? error) is not { } values) {
				return Fail(error!);
			}

			if (json) {
				WriteJson(output, values);
			} else {
				ValueQuery.Write(output, values);
			}

			return 0;
		}

		if (command == "routes") {
			var routes = RouteQuery.Run(data, positional.Skip(1).ToList(), lowId, highId);
			if (json) {
				WriteJson(output, routes);
			} else {
				TextReport.Routes(output, routes);
			}

			return 0;
		}

		if (command == "text") {
			if (positional.Count < 2) {
				return Fail("text takes one or more mission names.");
			}

			var text = TextQuery.Run(data, positional.Skip(1).ToList(), lowId, highId);
			if (json) {
				WriteJson(output, text);
			} else {
				TextQuery.Write(output, text);
			}

			return 0;
		}

		if (command == "lint") {
			if (es1 && generated) {
				return Fail("--generated checks the script.dat of ES2's mission load; ES1's lint reads the .MSN alone.");
			}

			var lint = es1 ? LintQuery.RunEs1(data, positional.Skip(1).ToList()) : LintQuery.Run(data, positional.Skip(1).ToList(), generated);
			if (json) {
				WriteJson(output, lint);
			} else {
				LintQuery.Write(output, lint);
			}

			return 0;
		}

		if (command == "repeats") {
			var repeats = es1 ? RepeatQuery.RunEs1(data, positional.Skip(1).ToList()) : RepeatQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, repeats);
			} else {
				RepeatQuery.Write(output, repeats);
			}

			return 0;
		}

		if (command == "conditions") {
			var conditions = es1 ? ConditionQuery.RunEs1(data, positional.Skip(1).ToList()) : ConditionQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, conditions);
			} else {
				ConditionQuery.Write(output, conditions);
			}

			return 0;
		}

		if (command == "orders" && es1) {
			if (routeSwitch || withPoint) {
				return Fail("--route-switch and --with-point filter ES2's row #15 order records; ES1 missions have no such row.");
			}

			var es1Orders = Es1OrderQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, es1Orders);
			} else {
				Es1OrderQuery.Write(output, es1Orders);
			}

			return 0;
		}

		if (command == "orders") {
			var orders = OrderQuery.Run(data, positional.Skip(1).ToList(), routeSwitch, withPoint);
			if (json) {
				WriteJson(output, orders);
			} else {
				TextReport.Orders(output, orders);
			}

			return 0;
		}

		if (command == "formations") {
			var formations = FormationQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, formations);
			} else {
				FormationQuery.Write(output, formations);
			}

			return 0;
		}

		if (command == "objectives") {
			var objectives = ObjectiveQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, objectives);
			} else {
				TextReport.Objectives(output, objectives);
			}

			return 0;
		}

		if (command == "actions") {
			var actions = ActionQuery.Run(data, positional.Skip(1).ToList());
			if (json) {
				WriteJson(output, actions);
			} else {
				TextReport.Actions(output, actions);
			}

			return 0;
		}

		if (command == "types") {
			if (positional.Count < 2 || RosterOf(positional[1]) is not { } listed) {
				return Fail("types takes structures, mechs or flyers.");
			}

			var table = Enumerable.Range(0, data.TypeCount(listed))
				.Select(t => new { Type = t, Hex = $"0x{t:x2}", Name = data.TypeName(listed, t) })
				.ToList();
			if (json) {
				WriteJson(output, table);
			} else {
				foreach (var row in table) {
					output.WriteLine($"{row.Type,3}  {row.Hex}  {row.Name}");
				}
			}

			return 0;
		}

		if (RosterOf(command) is not { } kind) {
			return Fail($"Unknown command {positional[0]}.");
		}

		if (type == null) {
			return Fail($"{command} needs --type <index|name>.");
		}

		if (TypeQuery.ResolveTypes(data, kind, type) is not { } types) {
			return Fail($"No {Roster.Noun(kind)} type is named {type}; `types {command}` lists them.");
		}

		if (es1) {
			var es1Query = Es1TypeQuery.Run(data, kind, types);
			if (json) {
				WriteJson(output, es1Query);
			} else {
				Es1TypeQuery.Write(output, data, es1Query, variants);
			}

			return 0;
		}

		var query = TypeQuery.Run(data, kind, types);
		if (json) {
			WriteJson(output, query);
		} else {
			TextReport.Types(output, data, query, variants);
		}

		return 0;
	}

	/// <summary>
	/// The line an ES2-only command prints over an ES1 install: why it has no ES1 answer (docs/es1/formats/msn-mission-file.md#the-layout).
	/// Null for a command that answers for both games.
	/// </summary>
	private static string? Es2Only(string command) => command switch {
		"text" => "ES1 missions have no text rows: their .ENG holds the shell's briefing, objectives and debriefing, which the mission load does not read.",
		"objectives" => "ES1 missions have no objectives row (ES2's row #17).",
		"actions" => "actions reads ES2's row #10 actions, their counters, messages and timers; it has no ES1 counterpart.",
		"routes" => "routes reads ES2's row #8 routes and the row #15 orders and row #17 objectives naming them; it has no ES1 counterpart.",
		"formations" => "formations reads ES2's row #16 structure groups by their BFORMS.DAT formation; it has no ES1 counterpart.",
		"records" or "header" => $"{command} reads ES2's .MSN rows by their typed records; it has no ES1 counterpart.",
		_ => null,
	};

	/// <summary>The line an ES1-only command prints over an ES2 install: why it has no ES2 answer. Null for any other command.</summary>
	private static string? Es1Only(string command) => command switch {
		"gau" => "gau reads ES1's gau\\<name>.GAU cockpit layouts; ES2's layout (docs/retail/formats/gau-cockpit-layout.md) has its own reader, which this command does not use.",
		"menu" => "menu reads ES1's dlg\\MENU<n>.DLG menu layouts; ES2's shell builds its screens in code (docs/retail/shell/widgets.md).",
		_ => null,
	};

	private static int Chassis(TextWriter output, RetailData data, string? type, string? spec, bool json) {
		if (data.Chassis.FirstOrDefault(c => c.Bytes != null)?.Bytes is not { } sample) {
			return Fail($"No chassis record in the simulator's archives.");
		}

		var fields = ChassisQuery.Fields(data.ChassisModel, sample.Length);
		if (PickChassis(data, data.Chassis, c => c.Index, type) is not { } chassis) {
			return Fail($"No chassis is named {type}; `types mechs` lists them.");
		}

		if (spec == null) {
			if (json) {
				WriteJson(output, fields);
			} else {
				ChassisQuery.WriteFields(output, fields, sample.Length);
			}

			return 0;
		}

		if (ChassisQuery.ResolveOffset(fields, spec, sample.Length, out var named, out string? error) is not { } offset) {
			return Fail(error!);
		}

		var result = ChassisQuery.Run(data.ChassisModel, chassis, fields, offset, named);
		if (json) {
			WriteJson(output, result);
		} else {
			ChassisQuery.Write(output, result);
		}

		return 0;
	}

	private static int Gau(TextWriter output, RetailData data, string? type, string? spec, string? ints, bool loaded, bool json) {
		if (data.CockpitLayouts.All(l => l.File == null)) {
			return Fail($"No cockpit layout in the simulator's archives.");
		}

		var blocks = GauQuery.Blocks();
		if (PickChassis(data, data.CockpitLayouts, l => l.Index, type) is not { } layouts) {
			return Fail($"No chassis is named {type}; `types mechs` lists them.");
		}

		if (spec == null) {
			if (ints != null) {
				return Fail("--ints takes a window of the block --block names.");
			}

			if (json) {
				WriteJson(output, blocks);
			} else {
				GauQuery.WriteBlocks(output, blocks);
			}

			return 0;
		}

		if (GauQuery.ResolveWindow(blocks, spec, ints, out var block, out string? error) is not { } offsets) {
			return Fail(error!);
		}

		var result = GauQuery.Run(layouts, blocks, offsets, block, loaded);
		if (json) {
			WriteJson(output, result);
		} else {
			GauQuery.Write(output, result);
		}

		return 0;
	}

	private static int Strings(TextWriter output, StringFile? table, string file, string? spec, bool json) {
		if (table is not { } strings) {
			return Fail($"No {file} string table in the simulator's archives.");
		}

		if (spec == null) {
			var groups = StringQuery.Groups(strings);
			if (json) {
				WriteJson(output, groups);
			} else {
				StringQuery.WriteGroups(output, groups);
			}

			return 0;
		}

		if (!RecordLayout.TryParseNumber(spec, out int group) || group < 0 || group >= strings.GroupCount) {
			return Fail($"--group takes a group index, 0-{strings.GroupCount - 1}.");
		}

		var entries = StringQuery.Entries(strings, group);
		if (json) {
			WriteJson(output, entries);
		} else {
			StringQuery.WriteEntries(output, group, entries);
		}

		return 0;
	}

	/// <summary>The entries of the chassis a type names (all when null), or null when it names none of them.</summary>
	/// <param name="data">The retail data.</param>
	/// <param name="entries">The entries to pick from.</param>
	/// <param name="index">Gives an entry's chassis index.</param>
	/// <param name="type">The chassis type.</param>
	private static IReadOnlyList<T>? PickChassis<T>(RetailData data, IReadOnlyList<T> entries, Func<T, int> index, string? type) {
		if (type == null) {
			return entries;
		}

		return TypeQuery.ResolveTypes(data, RosterKind.Mech, type) is { } types && entries.Where(e => types.Contains(index(e))).ToList() is { Count: > 0 } picked
			? picked
			: null;
	}

	private static RosterKind? RosterOf(string word) => word.ToLowerInvariant() switch {
		"structures" or "bases" => RosterKind.Base,
		"mechs" or "hercs" => RosterKind.Mech,
		"flyers" => RosterKind.Flyer,
		_ => null,
	};

	private static readonly JsonSerializerOptions JsonOptions = new() {
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static void WriteJson<T>(TextWriter output, T value) => output.WriteLine(JsonSerializer.Serialize(value, JsonOptions));

	private static int Fail(string message) {
		Console.Error.WriteLine(message);
		return 2;
	}
}
