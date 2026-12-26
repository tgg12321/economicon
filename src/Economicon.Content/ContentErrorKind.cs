// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What is wrong, as one name a game can show, a tool can match on and a modder can look up. Later loading
/// stages add their own kinds here; <see cref="ContentError.NameOf(ContentErrorKind)"/> gives each one its name.
/// </summary>
public enum ContentErrorKind
{
    /// <summary>No fault: the default value.</summary>
    None = 0,

    /// <summary>The file holds no value at all.</summary>
    EmptyDocument = 1,

    /// <summary>The file holds a second value after the first one ended.</summary>
    TwoTopLevelValues = 2,

    /// <summary>A character where a value cannot start.</summary>
    StrayCharacter = 3,

    /// <summary>A member of an object does not start with a name in quotes.</summary>
    ExpectedMemberName = 4,

    /// <summary>No colon after a member name.</summary>
    MissingColon = 5,

    /// <summary>A member name and colon with no value after them.</summary>
    MissingValue = 6,

    /// <summary>No comma between two members or two items.</summary>
    MissingComma = 7,

    /// <summary>An object that the file never closes.</summary>
    UnclosedObject = 8,

    /// <summary>An array that the file never closes.</summary>
    UnclosedArray = 9,

    /// <summary>A string that the file never closes.</summary>
    UnclosedString = 10,

    /// <summary>A block comment that the file never closes.</summary>
    UnclosedComment = 11,

    /// <summary>A backslash escape that JSON does not allow.</summary>
    InvalidEscape = 12,

    /// <summary>A <c>\u</c> escape for half of a surrogate pair, which is not a character.</summary>
    UnpairedSurrogate = 13,

    /// <summary>A raw control character inside a string, which must be written as an escape.</summary>
    ControlCharacterInString = 14,

    /// <summary>
    /// A number JSON does not allow, such as a leading zero or an exponent with no digits, or one no value
    /// of the field's own type can hold.
    /// </summary>
    MalformedNumber = 15,

    /// <summary>The file's bytes are not valid UTF-8 text.</summary>
    InvalidUtf8 = 16,

    /// <summary>More levels of objects and arrays than the reader accepts.</summary>
    NestingTooDeep = 17,

    /// <summary>One object names the same member twice, so which value was meant is not knowable.</summary>
    RepeatedKey = 18,

    /// <summary>There is no folder or archive for the pack to read.</summary>
    PackNotFound = 19,

    /// <summary>The pack holds no file at the path that was asked for.</summary>
    FileNotInPack = 20,

    /// <summary>A path that is not a path inside a pack: it leaves the pack, or no pack could hold it.</summary>
    PathNotInsidePack = 21,

    /// <summary>The pack holds a symbolic link or a junction, which a pack may not.</summary>
    PackHoldsLink = 22,

    /// <summary>Two files of one pack have paths that differ only in case.</summary>
    PathsDifferOnlyInCase = 23,

    /// <summary>One file of the pack holds more bytes than a pack's file may.</summary>
    FileTooLarge = 24,

    /// <summary>The pack holds no manifest, so nothing says what pack it is.</summary>
    ManifestMissing = 25,

    /// <summary>A file names a field the thing it describes does not have.</summary>
    UnknownField = 26,

    /// <summary>A field holds something of the wrong kind, <c>null</c> and a malformed ID included.</summary>
    WrongFieldType = 27,

    /// <summary>A file leaves out a field the thing it describes must declare.</summary>
    MissingField = 28,

    /// <summary>A pack ID that does not follow the rule every engine and mod name follows.</summary>
    MalformedPackId = 29,

    /// <summary>A version that is not written as three numbers.</summary>
    MalformedVersion = 30,

    /// <summary>A range of game versions that is not written as a range, or that no version could match.</summary>
    MalformedGameVersions = 31,

    /// <summary>A content pack claims a pack ID the engine keeps for itself.</summary>
    ReservedPackId = 32,

    /// <summary>Two packs of one set call themselves the same thing.</summary>
    DuplicatePackId = 33,

    /// <summary>The pack's archive, or an entry of it, is not an archive a reader can make sense of.</summary>
    ArchiveCorrupt = 34,

    /// <summary>Everything read out of the pack's archive unpacks to more bytes than a pack may.</summary>
    ArchiveTooLarge = 35,

    /// <summary>The pack's archive holds more entries than a pack may.</summary>
    TooManyEntries = 36,

    /// <summary>An entry unpacks to more bytes for each byte read than any real content file does.</summary>
    CompressesTooWell = 37,

    /// <summary>Two files of one pack have the same path, which no folder could hold.</summary>
    PathTwiceInPack = 38,

    /// <summary>A pack depends on a pack the set it loads with has not.</summary>
    MissingDependency = 39,

    /// <summary>Packs depend on each other in a circle, so no order can put each after the others.</summary>
    DependencyCycle = 40,

    /// <summary>A pack works with game versions that do not include the game that is running.</summary>
    GameVersionMismatch = 41,

    /// <summary>The player's own order puts a pack before a pack it depends on.</summary>
    PlayerOrderBreaksDependency = 42,

    /// <summary>A def names a def type that nobody registered, so nothing says what fields it has.</summary>
    UnknownDefType = 43,

    /// <summary>Two defs of one pack call themselves the same thing, so which one was meant is not knowable.</summary>
    DefIdTwiceInPack = 44,

    /// <summary>A def has a field under a name the loader and patching keep for themselves.</summary>
    ReservedFieldName = 45,

    /// <summary>A list field holds more items than <see cref="DefSet.MaxListLength"/>.</summary>
    ListTooLong = 46,

    /// <summary>A text field holds more bytes than <see cref="DefSet.MaxTextBytes"/>.</summary>
    TextTooLong = 47,

    /// <summary>A rule a def carries is not written the way a rule is written.</summary>
    RuleSyntax = 48,

    /// <summary>
    /// A rule a def carries is written the way a rule is, but says something it cannot mean: types that do
    /// not go together, a function or a name that is not there, a field of its def no rule can read, or a
    /// kind its target does not accept.
    /// </summary>
    RuleType = 49,

    /// <summary>
    /// The versions of a pack a dependency says it needs are not written as a range, or are a range no
    /// version could match.
    /// </summary>
    MalformedDependencyVersions = 50,

    /// <summary>
    /// A pack a dependency names is there, at a version outside the versions that dependency says it needs.
    /// </summary>
    DependencyVersionMismatch = 51,

    /// <summary>
    /// A def refers to a def no pack of the load declares, so there is nothing for the reference to mean.
    /// </summary>
    MissingReference = 52,

    /// <summary>A def names a def as its parent that no pack of the set declares.</summary>
    MissingParent = 53,

    /// <summary>Defs name each other as parent in a circle, so none of them has a parent to resolve from.</summary>
    ParentCycle = 54,

    /// <summary>A def has more defs above it in its parent chain than a def may inherit through.</summary>
    ParentChainTooLong = 55,

    /// <summary>A pack patches, replaces or removes a def no pack of the set declares any more.</summary>
    OperationOnMissingDef = 56,

    /// <summary>A pack adds a def as one that is new under an ID an earlier pack has already declared.</summary>
    DefIdAlreadyDeclared = 57,

    /// <summary>A pack's picture is not a PNG the reader understands, or is larger than it allows.</summary>
    PictureUnreadable = 58,

    /// <summary>A field holds a number outside the bounds its def type allows.</summary>
    FieldOutOfRange = 59,

    /// <summary>The file is in the pack but the file system would not give its bytes: it is held open by
    /// another writer, or the pack folder's permissions refuse the read.</summary>
    FileUnreadable = 60,

    /// <summary>The pack carries code and this host loads none: a native build has no way to load an
    /// assembly, so a pack that needs one cannot be part of the run.</summary>
    HostLoadsNoCode = 61,

    /// <summary>The manifest says the pack's assembly is part of the simulation, but the assembly carries no
    /// tier stamp, so there is nothing that says which determinism rules it was built under.</summary>
    AssemblyNotStampedWithTier = 62,

    /// <summary>The pack's assembly declares no module, so loading it would add nothing to a run: a mod's
    /// code reaches the engine through the modules its assembly declares and through nothing else.</summary>
    AssemblyDeclaresNoModule = 63,

    /// <summary>A type the assembly declares as one of its modules cannot be used as one: it does not
    /// implement the module interface, or it cannot be made without arguments.</summary>
    DeclaredModuleUnusable = 64,

    /// <summary>The manifest says the pack carries code but names no assembly to load, so nothing the pack
    /// says it brings would ever run.</summary>
    CodeWithNoAssemblyNamed = 65,

    /// <summary>The manifest names an assembly without saying the pack carries code, so a host deciding by
    /// that field alone would skip code the pack means to run.</summary>
    AssemblyNamedWithoutCode = 66,

    /// <summary>Two packs' assemblies declare a module of one ID, which no world could tell apart, so neither
    /// pack's code can be part of a run.</summary>
    DuplicateModuleId = 67,

    /// <summary>A pack's code is built on an assembly another pack carries, and the manifest never named that
    /// pack as a dependency, so a run could start with the code and without the pack it needs.</summary>
    CodeFromAnUndeclaredPack = 68,

    /// <summary>A pack's code declares a module whose ID is not under the pack's own ID, so the pack would
    /// answer for content another pack's ID stands for.</summary>
    ModuleIdOutsideItsPack = 69,

    /// <summary>The file a pack names as code is not a .NET assembly the runtime can load.</summary>
    FileIsNotAnAssembly = 70,

    /// <summary>A pack's code asks for a member that is not in the assembly the run handed it, which is what
    /// a mod built against a build it was not given looks like.</summary>
    CodeNeedsAMissingMember = 71,

    /// <summary>Making a module a pack's code declares threw, so the module cannot reach a world.</summary>
    ModuleThrewWhenMade = 72,

    /// <summary>
    /// Two defs word one text in one language, so which wording a widget would show is not knowable and one
    /// of them would never be read.
    /// </summary>
    TextWordedTwiceInOneLanguage = 73,

    /// <summary>
    /// A wording's placeholder is not written the way one is: it is never closed, it names nothing between
    /// its braces, or a brace of the wording's own was not doubled.
    /// </summary>
    MalformedPlaceholder = 74,

    /// <summary>
    /// A wording fills a placeholder the wording of the same text in the default language has not, so
    /// nothing the code filling that text hands it would fill the placeholder.
    /// </summary>
    PlaceholderTheFallbackLacks = 75,

    /// <summary>A widget of a layout names a kind of widget nothing this game registered.</summary>
    UnknownWidgetKind = 76,

    /// <summary>A screen of a layout names a view model nothing this game registered, so its widgets have
    /// nothing to be bound to.</summary>
    UnknownViewModel = 77,

    /// <summary>A widget of a layout is on a screen no pack of the load declares, so no screen anything can
    /// open holds it.</summary>
    ScreenNotDeclared = 78,

    /// <summary>A widget of a layout names a widget that no pack of the load declares, or one of another
    /// screen: a widget is held by, and is about, a widget of its own screen.</summary>
    WidgetNotOnTheScreen = 79,

    /// <summary>Widgets of a layout hold each other in a circle, so no screen's root holds any of them.</summary>
    WidgetsHoldEachOther = 80,

    /// <summary>A widget of a layout is held more widgets deep than a screen may nest.</summary>
    WidgetNestedTooDeep = 81,

    /// <summary>A widget of a layout names a bound property or a command its screen's view model has none
    /// of, so the widget would show or give nothing.</summary>
    UnknownBinding = 82,

    /// <summary>A widget of a layout shows a kind of value, or a number of columns, that the bound property
    /// it names does not hold.</summary>
    BindingOfAnotherKind = 83,

    /// <summary>A layout writes a field for a widget whose kind has nothing to read it with: a binding on a
    /// kind that shows no bound value, a command on one that gives none, a range on one that reads no
    /// number, or another widget it is said to be about.</summary>
    FieldTheWidgetKindHasNot = 84,

    /// <summary>A widget of a layout carries a style class no style of any theme of the load sets on that
    /// kind of widget, so nothing would ever style the widget by it.</summary>
    StyleClassNothingStyles = 85,

    /// <summary>A widget of a layout names a text no pack of the load words, so the widget would show the
    /// ID itself rather than a line of the game.</summary>
    TextNothingWords = 86,

    /// <summary>The pack's presentation assembly declares no screens, so loading it would draw nothing: a
    /// mod's presentation code reaches the interface through the screens its assembly declares and through
    /// nothing else.</summary>
    AssemblyDeclaresNoScreens = 87,

    /// <summary>A type the assembly declares as its screens cannot be used as such: it does not implement
    /// the screens interface, or it cannot be made without arguments.</summary>
    DeclaredScreensUnusable = 88,

    /// <summary>Making the screens a pack's presentation code declares threw, so they reach no game.</summary>
    ScreensThrewWhenMade = 89,

    /// <summary>The screens a pack brings call themselves by an ID under another pack's name, which would let
    /// one mod claim the screens of a pack the player never installed.</summary>
    ScreensIdOutsideItsPack = 90,
}
