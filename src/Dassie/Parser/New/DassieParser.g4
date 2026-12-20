parser grammar DassieParser;

options { tokenVocab = DassieLexer; }

@header {
    #pragma warning disable CS0108
}

// =====================================================================================================================
// Notes
// =====================================================================================================================
//
// Statement separation:
// The parser never sees line breaks. DassieLexerBase turns every line break that ends a statement into a Semicolon
// token and hides all others (e.g. line breaks inside parentheses or after a binary operator). It also guarantees that
// every statement in a file or brace block is terminated by exactly one Semicolon, so lists of statements are simply
// written as (item Semicolon)*.
//
// Tokens produced by DassieLexerBase rather than by a lexer rule:
//   Call_Open_Paren         '(' glued to a preceding identifier, 'this', ')' or ']'. 'f(x).y' is '(f(x)).y', while
//                           'f (x).y' passes '(x).y' to f. Like 'f (a, b)', 'f(a, b)' passes one tuple argument.
//   String_Processor_Colon  ':' glued to a string literal on both sides: "...":Processor. A ':' with whitespace
//                           before it is always a dictionary separator or an elif/else marker.
//   String_Colon            ':' glued to a string literal on the left only, followed by a name and not directly
//                           inside of '[...]'. A processor ('x = "...": utf8') unless it starts an elif or match
//                           case ('? a = "...": b = c'), see IsStringProcessor.
//
// Expression ladder, from loosest to tightest binding:
//   expression              x ? cond, x !? cond (statement modifiers; apply to everything on their left)
//                           typed declarations  x: T = value  (only here, so that ':' after an if body is an elif)
//   assignment_expression   <Attr> e;  x = e, a.b = e, *p = e, (a, b) = e  (right associative)
//                           keyword expressions: lambdas, func pointers, if/unless, loops, try, $throw, $lock
//                           (they extend as far right as possible; as an operand of an operator they need parens)
//   operator_expression     <-
//                           ->
//                           ..?
//                           ||   &&
//                           |    ^    &
//                           ==  !=
//                           <  <=  >  >=  :?  <:  <?:
//   range_level             a..b  a..  ..b  ..
//   arithmetic_expression   <<  >>
//                           +  -
//                           *  /  %  %%
//                           -  +  !  ~  &(byref)  *(dereference)  (prefix)
//                           **  (right associative, right operand may be unary: 2 ** -1)
//                           a <+> b  (custom operators)
//   application             f x, y  (juxtaposition; arguments extend as far right as possible)
//   postfix                 a.b  a[T]  f(x)  a::i
//   primary
//
// Conditions (if/elif/unless, loops, $lock, match subjects and cases, postfix ?/!?) are operator_expressions: they
// cannot contain an unparenthesized assignment, so '? a = b = c' is 'if a then (b = c)'.
//
// The following are resolved by alternative order (greedy), as is usual for these constructs:
//   - nested juxtaposed calls: 'f g a, b' is 'f (g a, b)', and 'f x + 1' is 'f (x + 1)'
//   - dangling elif/else/catch/finally: they attach to the innermost open construct
//   - generic arguments: an argument that is both a valid type and a valid expression ('List[T]', 'a[i]') is a type
// All other alternatives are disjoint.
//
// Semantic predicates:
// The parser runs in SLL mode first, which does not know the rule that invoked the current one and so cannot tell, for
// example, whether '=' may follow an argument. Where that matters, a predicate (see DassieParserExtensions.cs) supplies
// the missing context, so that the slower LL mode is practically never needed for valid files. Predicates must be at
// the left edge of an alternative, otherwise prediction ignores them.

// =====================================================================================================================
// Files
// =====================================================================================================================

// Compiler directives may only precede imports if an import follows them; later directives belong to the file body.
compilation_unit
    : ((special_symbol Semicolon)* (import_directive | export_directive) Semicolon)* file_body EOF
    ;

file_body
    : ((type | local_function | top_level_member | expression) Semicolon)*
    ;

import_directive
    : Exclamation_Mark? Import full_identifier (Comma full_identifier)* #basic_import
    ;

export_directive
    : Export full_identifier
    ;

full_identifier
    : Identifier (Dot Identifier)*
    ;

code_block
    : Open_Brace (placeholder Semicolon | ((local_function | expression) Semicolon)*) Close_Brace
    ;

placeholder
    : Dot
    ;

// =====================================================================================================================
// Expressions
// =====================================================================================================================

expression
    : expression postfix_if_branch                                                          #postfix_if_expression
    | expression postfix_unless_branch                                                      #postfix_unless_expression
    | (Var | Val)? Identifier Colon type_name assignment_operator assignment_expression     #typed_local_declaration
    | (Var | Val)? Identifier Colon type_name                                               #uninitialized_local_declaration
    | assignment_expression                                                                 #plain_expression
    ;

// Attributes, if any, apply to the whole operand: <A> <B> x
assignment_expression
    : attribute* assignment_operand
    ;

assignment_operand
    : {!this.IsInCondition()}? assignment_form
    | keyword_expression
    | operator_expression
    ;

assignment_form
    : (Var | Val)? Identifier assignment_operator assignment_expression                    #local_declaration_or_assignment
    | assignment_target assignment_operator assignment_expression                          #assignment
    ;

// Anything assignable except a plain identifier (see #local_declaration_or_assignment). A target never ends with a
// call, which keeps 'f(x) = ...' and 'f x = ...' unambiguous local functions.
assignment_target
    : Asterisk+ postfix_level
    | (Identifier | this_atom | expression_atom) (call_arguments* target_suffix)+
    | Open_Paren deconstruction_element (Comma deconstruction_element)+ Close_Paren
    | Open_Paren (Identifier | assignment_target) Close_Paren
    | wildcard_atom
    ;

target_suffix
    : Dot Identifier
    | generic_arg_list
    | Double_Colon index_operand
    ;

deconstruction_element
    : (Var | Val)? Identifier
    | assignment_target
    ;

assignment_operator
    : Equals
    | Plus_Equals
    | Minus_Equals
    | Asterisk_Equals
    | Slash_Equals
    | Double_Asterisk_Equals
    | Percent_Equals
    | Double_Percent_Equals
    | Tilde_Equals
    | Double_Less_Than_Equals
    | Double_Greater_Than_Equals
    | Bar_Equals
    | Ampersand_Equals
    | Double_Bar_Equals
    | Double_Ampersand_Equals
    | Caret_Equals
    | Dot_Equals
    | Double_Question_Mark_Equals
    ;

// Expressions that start with a keyword or parameter list and end with an expression that extends as far right as
// possible. They can appear wherever an assignment_expression can; as operands of operators they need parentheses.
keyword_expression
    : (parenthesized_parameter_list (Colon type_name)? | bare_lambda_parameter) Equals_Greater assignment_expression  #anonymous_function_expression
    // Must precede #function_pointer_expression: '[func x: (T, U) => x]' is not 'func x' followed by ':'
    | op=(Func | Func_Ampersand) func_lambda                                                #func_lambda_expression
    | op=(Func | Func_Ampersand) function_pointer_parameter_list function_pointer_target    #function_pointer_expression
    | if_branch (Semicolon? elif_branch)* (Semicolon? else_branch)?                         #prefix_if_expression
    | unless_branch (Semicolon? else_unless_branch)* (Semicolon? else_branch)?              #prefix_unless_expression
    | At_Sign
        ( Open_Paren (Var | Val)? Identifier (Comma (Var | Val)? Identifier)? Close_Paren
        | (Var | Val)? Identifier (Comma (Var | Val)? Identifier)?
        )
        Colon_Greater_Than operator_expression Equals assignment_expression                 #foreach_loop
    | At_Sign operator_expression Equals assignment_expression                              #while_loop
    | Exclamation_At operator_expression Equals assignment_expression                       #until_loop
    | try_branch (Semicolon? catch_branch)* (Semicolon? fault_branch)? (Semicolon? finally_branch)?  #try_expression
    | Raise assignment_expression                                                           #raise_expression
    | Raise                                                                                 #rethrow_exception
    | Lock operator_expression Equals assignment_expression                                 #lock_statement
    ;

// After 'func', a single parameter may have a type without needing parentheses: 'func x: int => ...'. Several
// parameters need them, because 'f func a, b => c' passes two arguments.
func_lambda
    : (parenthesized_parameter_list (Colon type_name)? | bare_parameter) Equals_Greater assignment_expression
    ;

// Anything that can name a function. Never starts with '[', which would be read as generic arguments of the return type.
function_pointer_target
    : (Identifier | this_atom | expression_atom) (call_arguments | target_suffix)*
    ;

// Binary operators from '<-' down to comparisons and type tests, listed from tightest to loosest binding.
// Each level is a single alternative (e.g. op=(Plus | Minus)), so operators of a level are left associative.
// Keeping all levels in one left-recursive rule makes an operand cost one parse-tree node instead of one per level.
operator_expression
    : operator_expression op=(Less_Than | Less_Equals | Greater_Than | Greater_Equals) operator_expression   #comparison_expression
    | operator_expression Colon_Question_Mark type_name                                     #isinstance_expression
    | operator_expression Less_Than_Colon type_name                                         #conversion_expression
    | operator_expression Less_Than_Question_Mark_Colon type_name                           #safe_conversion_expression
    | operator_expression op=(Double_Equals | Exclamation_Equals) operator_expression       #equality_expression
    | operator_expression Ampersand operator_expression                                     #and_expression
    | operator_expression Caret operator_expression                                         #xor_expression
    | operator_expression Bar operator_expression                                           #or_expression
    | operator_expression Double_Ampersand operator_expression                              #logical_and_expression
    | operator_expression Double_Bar operator_expression                                    #logical_or_expression
    | operator_expression Double_Dot_Question_Mark operator_expression                      #implementation_query_expression
    | operator_expression Arrow_Right operator_expression                                   #right_pipe_expression
    | operator_expression Arrow_Left operator_expression                                    #left_pipe_expression
    | range_level                                                                           #range_operand
    ;

// Ranges are a separate rule: inside operator_expression, 'a .. -1' could also be read as '(a..) - 1'.
range_level
    : range_level Double_Dot arithmetic_expression                                          #delimited_range_expression
    | range_level Double_Dot                                                                #open_ended_range_expression
    | Double_Dot arithmetic_expression                                                      #closed_ended_range_expression
    | Double_Dot                                                                            #full_range_expression
    | arithmetic_expression                                                                 #arithmetic_operand
    ;

// Tightest to loosest: custom operators, '**' (right associative), prefix operators, multiplicative, additive, shift.
arithmetic_expression
    : arithmetic_expression Custom_Operator arithmetic_expression                           #custom_operator_binary_expression
    | <assoc=right> arithmetic_expression Double_Asterisk arithmetic_expression             #power_expression
    | Minus arithmetic_expression                                                           #unary_negation_expression
    | Plus arithmetic_expression                                                            #unary_plus_expression
    | Exclamation_Mark arithmetic_expression                                                #logical_negation_expression
    | Tilde arithmetic_expression                                                           #bitwise_complement_expression
    | Ampersand arithmetic_expression                                                       #byref_expression
    | Asterisk arithmetic_expression                                                        #dereference_expression
    | arithmetic_expression op=(Asterisk | Slash | Percent | Double_Percent) arithmetic_expression   #multiplicative_expression
    | arithmetic_expression op=(Plus | Minus) arithmetic_expression                         #additive_expression
    | arithmetic_expression op=(Double_Less_Than | Double_Greater_Than) arithmetic_expression #shift_expression
    | application_expression                                                                #application_operand
    ;

// Juxtaposition call. A first argument cannot start with a token that is also a binary or postfix operator
// ('-', '+', '*', '&', '..', '^', '<', '?', '!?', '['), so 'f -1' is a subtraction, 'f * p' a multiplication and
// 'f [x]' a generic instantiation; write 'f (-1)', 'f (*p)' or 'f ([x])' to pass such an argument.
application_expression
    : postfix_level ({this.CanStartArgument()}? arglist)?
    ;

arglist
    : argument ({this.ContinuesArgumentList()}? Comma argument)* Double_Comma?
    ;

argument
    : ({this.IsNamedArgument()}? Identifier Colon)? argument_expression
    ;

// Arguments cannot be unparenthesized assignments ('f (x = 5)'); 'f x = ...' declares a local function.
argument_expression
    : attribute* (keyword_expression | operator_expression)
    ;

postfix_level
    : postfix_level Dot Identifier                                                          #member_access_expression
    | postfix_level generic_arg_list                                                        #generic_instantiation_expression
    | postfix_level call_arguments                                                          #call_expression
    | postfix_level Double_Colon index_operand                                              #index_expression
    | primary_expression                                                                    #postfix_operand
    ;

// A glued call takes one argument, exactly like 'f (...)': nothing, a parenthesized expression or a tuple.
call_arguments
    : Call_Open_Paren (expression (Comma expression)* Comma?)? Close_Paren
    ;

// 'a::i.b' is '(a::i).b'; write 'a::(i.b)' or 'a::(1..3)' for anything but a (prefixed) primary.
index_operand
    : (Minus | Plus | Exclamation_Mark | Tilde)* primary_expression
    ;

// Used where a full expression would be ambiguous with the surrounding syntax (attribute and directive arguments).
simple_expression
    : (Minus | Plus | Exclamation_Mark | Tilde)* postfix_level
    ;

primary_expression
    : Identifier                                                                            #identifier_expression
    | atom                                                                                  #atom_expression
    | Open_Paren expression Comma (expression (Comma expression)* Comma?)? Close_Paren      #tuple_expression
    | At_Open_Bracket (assignment_expression (Comma assignment_expression)*)? Close_Bracket #array_expression
    | Open_Bracket (assignment_expression (Comma assignment_expression)*)? Close_Bracket    #list_initializer_expression
    | Open_Bracket dictionary_entry (Comma dictionary_entry)* Close_Bracket                 #dictionary_expression
    | Open_Bracket Colon Close_Bracket                                                      #dictionary_expression
    | code_block                                                                            #block_expression
    | match_expr                                                                            #match_expression
    | special_symbol                                                                        #special_symbol_expression
    | Caret integer_atom                                                                    #range_index_expression
    ;

dictionary_entry
    : operator_expression Colon assignment_expression
    ;

atom
    : expression_atom
    | integer_atom
    | real_atom
    | boolean_atom
    | string_atom
    | character_atom
    | empty_atom
    | wildcard_atom
    | this_atom
    ;

this_atom
    : This
    ;

expression_atom
    : Open_Paren expression Close_Paren
    ;

integer_atom
    : Integer_Literal
    | Binary_Integer_Literal
    | Hex_Integer_Literal
    ;

real_atom
    : Real_Literal
    ;

boolean_atom
    : True
    | False
    ;

string_atom
    : (String_Literal | Verbatim_String_Literal)
      ( String_Processor_Colon unrefined_type_name
      | {this.IsStringProcessor()}? String_Colon unrefined_type_name
      )?
    ;

character_atom
    : Character_Literal
    ;

empty_atom
    : Open_Paren Close_Paren
    ;

wildcard_atom
    : Underscore
    ;

identifier_atom
    : attribute* full_identifier
    ;

// =====================================================================================================================
// Control flow
// =====================================================================================================================

if_branch
    : Question_Mark operator_expression Equals assignment_expression
    ;

postfix_if_branch
    : Question_Mark operator_expression
    ;

elif_branch
    : (Colon | String_Colon) operator_expression Equals assignment_expression
    ;

else_branch
    : Colon Equals assignment_expression
    ;

unless_branch
    : Exclamation_Question operator_expression Equals assignment_expression
    ;

else_unless_branch
    : Exclamation_Colon operator_expression Equals assignment_expression
    ;

postfix_unless_branch
    : Exclamation_Question operator_expression
    ;

try_branch
    : Try Equals assignment_expression
    ;

catch_branch
    : Catch ((Identifier Colon)? type_name)? Equals assignment_expression
    ;

finally_branch
    : Finally Equals assignment_expression
    ;

fault_branch
    : Fault Equals assignment_expression
    ;

match_expr
    : Dollar_Sign operator_expression Equals match_block
    ;

match_block
    : Open_Brace (match_first_case Semicolon?)? (match_alternative_case Semicolon?)* (match_default_case Semicolon?)? Close_Brace
    ;

match_first_case
    : Question_Mark match_case_expression Equals assignment_expression
    ;

match_alternative_case
    : (Colon | String_Colon) match_case_expression Equals assignment_expression
    ;

match_default_case
    : Colon Equals assignment_expression
    ;

match_case_expression
    : operator_expression
    ;

function_pointer_parameter_list
    : (Open_Paren type_name (Comma type_name)* Close_Paren)? (Colon type_name)?
    ;

// =====================================================================================================================
// Attributes and compiler directives
// =====================================================================================================================

// Attribute arguments are simple expressions, because '>' would otherwise be ambiguous ('<A x > y> z').
// '<A(1, 2)>' passes one tuple argument, like a glued call.
attribute
    : Less_Than ((Identifier | Module) Colon)? unrefined_type_name (call_arguments | attribute_argument (Comma attribute_argument)*)? Greater_Than
    ;

attribute_argument
    : (Identifier Colon)? simple_expression
    ;

// Directive arguments are separated by whitespace, so they cannot be juxtaposition calls themselves.
special_symbol
    : Special_Symbol_Start (Identifier | Import) simple_expression* Close_Brace
    ;

// =====================================================================================================================
// Types and generics
// =====================================================================================================================

type_name
    : unrefined_type_name type_refinement?
    ;

unrefined_type_name
    : identifier_atom
    | Open_Paren union_or_tuple_type_member (Bar union_or_tuple_type_member)+ Close_Paren
    | Open_Paren union_or_tuple_type_member (Comma union_or_tuple_type_member)+ Close_Paren
    | unrefined_type_name generic_arg_list
    ;

type_refinement
    : Open_Brace (operator_expression | predicate) Semicolon Close_Brace
    ;

union_or_tuple_type_member
    : (Identifier Colon)? type_name
    ;

generic_arg_list
    : Open_Bracket generic_argument (Comma generic_argument)* Close_Bracket
    ;

// 'a[f { x }]' is an index, 'List[int { > 0 }]' a type argument
generic_argument
    : unrefined_type_name
    | operator_expression
    | unrefined_type_name type_refinement
    | predicate
    ;

predicate
    : identifier_atom Exclamation_Mark
    | inline_predicate
    ;

inline_predicate
    : inline_predicate Double_Ampersand inline_predicate
    | inline_predicate Double_Bar inline_predicate
    | inline_predicate_atom
    ;

// Operands bind tighter than '&&' and '||', so '< a && !b' combines two predicates.
inline_predicate_atom
    : Less_Than range_level
    | Less_Equals range_level
    | Greater_Than range_level
    | Greater_Equals range_level
    | Double_Equals range_level
    | Exclamation_Equals range_level
    | Exclamation_Mark range_level
    | Custom_Operator range_level
    ;

generic_parameter_list
    : Open_Bracket generic_parameter (Comma generic_parameter)* Close_Bracket
    ;

// ',' always separates parameters; several constraints are written as a tuple type: [T: (IFoo, IBar), U]
generic_parameter
    : generic_parameter_attribute* generic_parameter_variance? Identifier (Colon type_name)?
    | Single_Quote Single_Quote? Identifier (Colon type_name)?
    ;

generic_parameter_attribute
    : Ref
    | Val
    | Default
    ;

generic_parameter_variance
    : Plus                  // covariant
    | Minus                 // contravariant
    | Equals                // invariant
    ;

// =====================================================================================================================
// Type declarations
// =====================================================================================================================

type_access_modifier
    : Local
    | Global
    | Internal
    ;

type_special_modifier
    : Open
    ;

// A base type list after a parameter list needs parentheses around the parameters ('type P(x: int): Base');
// after a bare parameter list, ':' annotates the last parameter ('type P x : int').
type
    : attribute* type_access_modifier? type_special_modifier? type_kind Identifier generic_parameter_list?
      ( parenthesized_parameter_list inheritance_list?
      | bare_parameter (Comma bare_parameter)*
      | inheritance_list
      )?
      (Equals type_block)?
    ;

inheritance_list
    : Colon type_name (Comma type_name)*
    ;

type_kind
    : Ref? Type
    | Val (Exclamation_Mark Ampersand? | Ampersand Exclamation_Mark?)? Type
    | Template
    | Module
    ;

type_block
    : Open_Brace ((type_member | type | access_modifier_member_group) Semicolon)* Close_Brace
    | type_name
    ;

// =====================================================================================================================
// Members, functions and parameters
// =====================================================================================================================

field_access_modifier
    : Global
    | Local
    | Internal
    ;

field_declaration
    : field_access_modifier (Var | Val)? Identifier (Colon type_name)? Equals expression
    ;

member_access_modifier
    : Global
    | Local
    | Internal
    ;

member_oop_modifier
    : Closed
    ;

member_special_modifier
    : Extern
    | Inline
    | Static
    | Abstract
    | Literal
    ;

type_member
    : attribute* member_access_modifier? member_oop_modifier? member_special_modifier* member_declaration
    | external_block
    | special_symbol
    ;

// Members at file level need a modifier; without one, 'x = 5' and 'f x = x' are statements.
top_level_member
    : attribute*
      ( member_access_modifier member_oop_modifier? member_special_modifier*
      | member_oop_modifier member_special_modifier*
      | member_special_modifier+
      )
      member_declaration
    | attribute* operator_declaration
    | external_block
    ;

member_declaration
    : (Var | Val)? Identifier generic_parameter_list? (signature | Colon type_name)? (Equals expression)?   #method_or_field_declaration
    | Identifier generic_parameter_list? (Colon type_name)? Equals property_or_event_block                  #property_or_event_declaration
    | operator_declaration                                                                                  #custom_operator_declaration
    ;

operator_declaration
    : (Custom_Operator | Open_Paren Custom_Operator Close_Paren) signature Equals expression
    ;

access_modifier_member_group
    : (member_access_modifier | member_oop_modifier | member_special_modifier) member_special_modifier* Equals Open_Brace (type_member Semicolon)* Close_Brace
    ;

// A local function needs a parameter list; otherwise it would be a local declaration ('x = 5') or, with a generic
// parameter list, an element assignment ('a[i] = 5'). Write 'f[T]() = ...' for a generic function without parameters.
local_function
    : (Var | Val)? Identifier generic_parameter_list? signature Equals expression
    ;

// A return type requires a parenthesized parameter list: after a bare list, ':' annotates the last parameter.
signature
    : parenthesized_parameter_list (Colon type_name)?
    | bare_parameter (Comma bare_parameter)*
    ;

parenthesized_parameter_list
    : (Open_Paren | Call_Open_Paren) (parameter (Comma parameter)*)? Close_Paren
    ;

parameter_modifier
    // : Ampersand // ref
    : Ampersand_Greater // in
    | Less_Ampersand // out
    ;

parameter
    : attribute? (Val | Var)? parameter_modifier? Identifier Double_Dot? (Colon type_name)? (Equals expression)?
    ;

// Parameters outside parentheses take no attributes or default values.
bare_parameter
    : (Val | Var)? parameter_modifier? Identifier Double_Dot? (Colon type_name)?
    ;

// A lambda without parentheses has a single, untyped parameter: 'x => ...'; otherwise '(x: int, y) => ...'.
bare_lambda_parameter
    : (Val | Var)? parameter_modifier? Identifier Double_Dot?
    ;

add_handler
    : Add_Handler Equals expression
    ;

remove_handler
    : Remove_Handler Equals expression
    ;

property_getter
    : Get Equals expression
    ;

property_setter
    : Set Equals expression
    ;

property_or_event_block
    : Open_Brace (((add_handler | remove_handler) Semicolon?)+ | ((property_getter | property_setter) Semicolon?)+) Close_Brace
    ;

external_block
    : Extern String_Literal (Identifier Identifier)? Equals Open_Brace (type_member Semicolon)* Close_Brace
    ;