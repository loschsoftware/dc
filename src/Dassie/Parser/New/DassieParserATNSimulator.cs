using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Dfa;

namespace Dassie.Parser.New;

/// <summary>
/// Works around a performance problem in ANTLR's SLL conflict detection. If a decision involves semantic predicates,
/// <see cref="PredictionMode.HasSLLConflictTerminatingPrediction"/> merges all parser stacks again without a cache,
/// which takes exponential time for nested input such as <c>f a, (f a, (f a, (...)))</c>. This class does the same
/// merge with a cache. Predictions are unaffected.
/// </summary>
internal sealed class DassieParserATNSimulator(Antlr4.Runtime.Parser parser, ATN atn, DFA[] decisionToDFA, PredictionContextCache sharedContextCache)
    : ParserATNSimulator(parser, atn, decisionToDFA, sharedContextCache)
{
    // Identical to the base method of ANTLR 4.13.1 except for the call to WithoutPredicates
    protected override DFAState ComputeTargetState(DFA dfa, DFAState previousD, int t)
    {
        ATNConfigSet reach = ComputeReachSet(previousD.configSet, t, false);

        if (reach == null)
        {
            AddDFAEdge(dfa, previousD, t, ERROR);
            return ERROR;
        }

        DFAState state = new(reach);
        int predictedAlt = GetUniqueAlt(reach);

        if (predictedAlt != ATN.INVALID_ALT_NUMBER)
        {
            state.isAcceptState = true;
            state.configSet.uniqueAlt = predictedAlt;
            state.prediction = predictedAlt;
        }
        else if (PredictionMode.HasSLLConflictTerminatingPrediction(PredictionMode, WithoutPredicates(reach)))
        {
            state.configSet.conflictingAlts = GetConflictingAlts(reach);
            state.requiresFullContext = true;
            state.isAcceptState = true;
            state.prediction = state.configSet.conflictingAlts.NextSetBit(0);
        }

        if (state.isAcceptState && state.configSet.hasSemanticContext)
        {
            PredicateDFAState(state, atn.GetDecisionState(dfa.decision));

            if (state.predicates != null)
                state.prediction = ATN.INVALID_ALT_NUMBER;
        }

        return AddDFAEdge(dfa, previousD, t, state);
    }

    private ATNConfigSet WithoutPredicates(ATNConfigSet configs)
    {
        if (PredictionMode != PredictionMode.SLL || !configs.hasSemanticContext)
            return configs;

        // Must not be the simulator's own cache: this set merges stacks by different rules than SLL prediction does
        MergeCache cache = new();
        ATNConfigSet result = new();

        foreach (ATNConfig config in configs.configs)
            result.Add(new ATNConfig(config, SemanticContext.Empty.Instance), cache);

        return result;
    }
}