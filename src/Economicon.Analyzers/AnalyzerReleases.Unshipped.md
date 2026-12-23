; Unshipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md
; A rule added here belongs in tests/Economicon.Analyzers.Tests/CompilerWarmUp.cs too, or its first run lands
; on whichever fast test the compiler happens to run first and can take that test over the gate's limit.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
ECON0100 | Determinism | Error | FloatingPointInTierLAnalyzer, tier L state and arithmetic are not floating-point
ECON0101 | Determinism | Error | UnorderedEnumerationAnalyzer, simulation code does not enumerate a Dictionary or a HashSet
ECON0102 | Determinism | Error | MutableStaticStateAnalyzer, simulation code holds no mutable static state
ECON0103 | Determinism | Error | AsyncInSimCodeAnalyzer, simulation code is not async
ECON0104 | Determinism | Error | HashCodeInSimLogicAnalyzer, simulation logic does not hash strings or objects
ECON0105 | Determinism | Error | CultureDependentTextAnalyzer, parsing, formatting and comparing text are culture-invariant
ECON0106 | Determinism | Error | ReadonlyRandomSourceAnalyzer, readonly storage copies RandomSource and repeats its draws
ECON0110 | Logging | Error | LogMessageGenerator, a log method's value is of a type a log line cannot hold
ECON0111 | Logging | Error | LogMessageGenerator, a log method's declaration is not one the build can write
ECON0112 | Logging | Error | LogMessageGenerator, a log method's template does not match its values
ECON0120 | ByteFormat | Error | ByteFormatGenerator, a [ByteFormat] struct's member is of a type with no fixed size in the byte format
ECON0121 | ByteFormat | Error | ByteFormatGenerator, a [ByteFormat] struct's member cannot be set by the generated reader
ECON0122 | ByteFormat | Error | ByteFormatGenerator, a [ByteFormat] struct's declaration is not one the build can write into
ECON0130 | ViewModel | Error | ViewModelGenerator, a [ViewModel] class's declaration is not one the build can write into
ECON0131 | ViewModel | Error | ViewModelGenerator, a [Bound] property's declaration is not one the build can write
ECON0132 | ViewModel | Error | ViewModelGenerator, a [Bound] property is of a type the by-name lookup has no kind for
ECON0133 | ViewModel | Error | ViewModelGenerator, a [Bound] list's row holds a field no table column can show
ECON0134 | ViewModel | Error | ViewModelGenerator, a [ViewModel] class binds one name twice
ECON0135 | ViewModel | Error | ViewModelGenerator, a [ViewModel] class is in an assembly that holds simulation code
ECON0136 | ViewModel | Error | ViewModelGenerator, a [Bound] method is not one the build can give as a command
ECON0137 | ViewModel | Error | ViewModelGenerator, a [Bound] list's row gives the lookup no column it can read
ECON0138 | ViewModel | Error | ViewModelGenerator, a [Bound] list's row holds a field the lookup cannot read
