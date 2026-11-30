lexer grammar DassieLexer;

options { superClass = DassieLexerBase; }

// Token types that no lexer rule produces: DassieLexerBase retypes existing tokens to these.
//  - Call_Open_Paren:        '(' directly after an identifier, 'this', ')' or ']' (no whitespace): f(x).y is (f(x)).y
//  - String_Processor_Colon: ':' glued to a string literal on both sides: "...":Processor
tokens { Call_Open_Paren, String_Processor_Colon }

channels { Comments_Channel, Whitespace_Channel }

@header {
    #pragma warning disable CS0108
}

Ws: Whitespace+ -> channel(Whitespace_Channel);

// The parser never sees line breaks as such: DassieLexerBase either turns them into
// statement separators (retyped to Semicolon) or moves them to the whitespace channel.

NewLine
	: ('\r\n' | '\r' | '\n' | '\u0085' | '\u2028' | '\u2029');

Delimited_Comment: '#[' (Delimited_Comment | .)*? ']#' -> channel(Comments_Channel);
Single_Line_Comment: '#' (~[[\r\n\u0085\u2028\u2029] InputCharacter*)? -> channel(Comments_Channel);
Unterminated_Delimited_Comment
	: '#[' (~[\]\r\n\u0085\u2028\u2029] | ']'+ ~[#\]\r\n\u0085\u2028\u2029])* ']'* -> channel(Comments_Channel);

Special_Symbol_Start: '${';

Import: 'import';
Export: 'export';

Type: 'type';
Module: 'module';
Template: 'template';
Global: 'global';
Local: 'local';
Internal: 'internal';
Static: 'static';
Open: 'open';
Closed: 'closed';
Abstract: 'abstract';
Extern: 'extern';

// Result: 'result';

Inline: 'inline';

Ref: 'ref';
Var: 'var';
Val: 'val';
Base: 'base';

Try: '$try' {!this.IsFollowedByIdentifierPart()}?;
Raise: '$throw' {!this.IsFollowedByIdentifierPart()}?;
Catch: '$catch' {!this.IsFollowedByIdentifierPart()}?;
Finally: '$finally' {!this.IsFollowedByIdentifierPart()}?;
Fault: '$fault' {!this.IsFollowedByIdentifierPart()}?;

Lock: '$lock' {!this.IsFollowedByIdentifierPart()}?;

True: 'true';
False: 'false';

This: 'this';

Func: 'func';
Func_Ampersand: 'func&';
Default: 'default';

Literal: 'literal';

Open_Paren: '(';
Close_Paren: ')';
Open_Paren_Bar: '(|';
Bar_Close_Paren: '|)';
Open_Bracket: '[';
Close_Bracket: ']';
Open_Brace: '{';
Close_Brace: '}';
Comma: ',';
Double_Comma: ',,';
Dot: '.';
Double_Dot: '..';
Double_Dot_Question_Mark: '..?';
Dot_Equals: '.=';
Colon: ':';
Colon_Greater_Than: ':>';
Less_Than_Colon: '<:';
Less_Than_Question_Mark_Colon: '<?:';
Double_Colon: '::';
Triple_Colon: ':::';
Colon_Question_Mark: ':?';
Semicolon: ';';
Underscore: '_';
Single_Quote: '\'';
Double_Quote: '"';
Question_Mark: '?';
Double_Question_Mark: '??';
Double_Question_Mark_Equals: '??=';
Exclamation_Mark: '!';
Exclamation_Question: '!?';
Exclamation_Colon: '!:';
At_Sign: '@';
At_Open_Bracket: '@[';
Exclamation_At: '!@';
Dollar_Sign: '$';
Caret: '^';
Caret_Equals: '^=';
Caret_Backslash: '^\\';
Percent_Caret: '%^';
Dollar_Backslash: '$\\';

Bar: '|';
Bar_GreaterThan: '|>';
LessThan_Bar: '<|';
Double_Bar: '||';
Bar_Equals: '|=';
Double_Bar_Equals: '||=';
Ampersand: '&';
Ampersand_Greater: '&>';
Less_Ampersand: '<&';
Double_Ampersand: '&&';
Double_Ampersand_Equals: '&&=';
Ampersand_Equals: '&=';
Less_Than: '<';
Greater_Than: '>';
Less_Equals: '<=';
Greater_Equals: '>=';
Double_Equals: '==';
Exclamation_Equals: '!=';

Plus: '+';
Plus_Equals: '+=';
Minus: '-';
Minus_Equals: '-=';
Asterisk: '*';
Asterisk_Equals: '*=';
Double_Asterisk: '**';
Double_Asterisk_Equals: '**=';
Slash: '/';
Backslash: '\\';
Slash_Equals: '/=';
Percent: '%';
Double_Percent: '%%';
Percent_Equals: '%=';
Double_Percent_Equals: '%%=';
Equals: '=';
Equals_Greater: '=>';

Tilde: '~';
Double_Tilde: '~~';
Tilde_Equals: '~=';
Double_Less_Than: '<<';
Double_Less_Than_Equals: '<<=';
Double_Greater_Than: '>>';
Double_Greater_Than_Equals: '>>=';

Arrow_Right: '->';
Arrow_Left: '<-';

Backtick: '`';

Add_Handler: '@add' {!this.IsFollowedByIdentifierPart()}?;
Remove_Handler: '@remove' {!this.IsFollowedByIdentifierPart()}?;
Get: '@get' {!this.IsFollowedByIdentifierPart()}?;
Set: '@set' {!this.IsFollowedByIdentifierPart()}?;

Identifier
	: IdentifierOrKeyword
	| Backtick ((~[^`\r\n\u0085\u2028\u2029]) | '^`' | '^^')+? Backtick
	;

Integer_Literal: [0-9] ('\''* [0-9])* Integer_Suffix?;
Hex_Integer_Literal: '0' [xX] ('\''* HexDigit)+ Integer_Suffix?;
Binary_Integer_Literal: '0' [bB] ('\''* [01])+ Integer_Suffix?;
Real_Literal: ([0-9] ('\''* [0-9])*)? '.' [0-9] ('\''* [0-9])* ExponentPart? [sdm]? | [0-9] ('\''* [0-9])* ([sdm] | ExponentPart [sdm]?);

Character_Literal: '\'' (~[^'\r\n\u0085\u2028\u2029] | CommonCharacter)? '\'';
String_Literal: '"' (~[^"\r\n\u0085\u2028\u2029] | CommonCharacter)* '"';
Verbatim_String_Literal: '^"' (~'"' | '""')* '"';

fragment CustomOperatorCharacter
	: Exclamation_Mark
	| Dollar_Sign
	| Percent
	| Ampersand
	| Asterisk
	| Plus
	| Minus
	| Dot
	| Slash
	| Less_Than
	| Equals
	| Greater_Than
	| Question_Mark
	| At_Sign
	| Caret
	| Bar
	| Tilde
	;

// Custom operators are lexed by maximal munch: 'x=-y' contains the operator '=-' (write 'x = -y').
// The named form '/name/' needs whitespace on both sides, so 'a/b/c' and '(a/b)*(c/d)' are plain divisions.
// (The first predicate must not be at the start of the rule: that would disable the lexer's DFA cache for every token.)
Custom_Operator
	: Open_Paren CustomOperatorCharacter Close_Paren
	| CustomOperatorCharacter CustomOperatorCharacter+
	| Slash {this.IsPrecededByWhitespace()}? IdentifierOrKeyword Slash {this.IsFollowedByWhitespace()}?
	;

fragment Integer_Suffix: [sS][bB] | [bB] | [sS] | [uU][sS] | [uU] | [lL] | [uU][lL] | [nN] | [uU][nN];
fragment ExponentPart: [eE] ('+' | '-')? [0-9] ('\''* [0-9])*;

fragment CommonCharacter
	: SimpleEscapeSequence
	| HexEscapeSequence
	| UnicodeEscapeSequence
	| InterpolationEscapeSequence
	;

fragment SimpleEscapeSequence
	: '^\''
	| '^"'
	| '^^'
	| '^0'
	| '^a'
	| '^b'
	| '^e'
	| '^f'
	| '^n'
	| '^r'
	| '^t'
	| '^v'
	;

fragment HexEscapeSequence
	: '^x' HexDigit
	| '^x' HexDigit HexDigit
	| '^x' HexDigit HexDigit HexDigit
	| '^x' HexDigit HexDigit HexDigit HexDigit
	;

fragment InterpolationEscapeSequence
	: '^{' (~[\r\n\u0085\u2028\u2029])* '}'
	;

fragment Whitespace
	: UnicodeClassZS //'<Any Character With Unicode Class Zs>'
	| '\u0009' //'<Horizontal Tab Character (U+0009)>'
	| '\u000B' //'<Vertical Tab Character (U+000B)>'
	| '\u000C' //'<Form Feed Character (U+000C)>'
	;

fragment UnicodeClassZS
	: '\u0020' // SPACE
	| '\u00A0' // NO_BREAK SPACE
	| '\u1680' // OGHAM SPACE MARK
	| '\u180E' // MONGOLIAN VOWEL SEPARATOR
	| '\u2000' // EN QUAD
	| '\u2001' // EM QUAD
	| '\u2002' // EN SPACE
	| '\u2003' // EM SPACE
	| '\u2004' // THREE_PER_EM SPACE
	| '\u2005' // FOUR_PER_EM SPACE
	| '\u2006' // SIX_PER_EM SPACE
	| '\u2008' // PUNCTUATION SPACE
	| '\u2009' // THIN SPACE
	| '\u200A' // HAIR SPACE
	| '\u202F' // NARROW NO_BREAK SPACE
	| '\u3000' // IDEOGRAPHIC SPACE
	| '\u205F' // MEDIUM MATHEMATICAL SPACE
	;

fragment InputCharacter: ~[\r\n\u0085\u2028\u2029];

fragment IdentifierOrKeyword
	: IdentifierStartCharacter IdentifierPartCharacter*
	;

// Identifier characters are defined by Unicode category, as in C#.
// Unicode escapes (^uXXXX) are accepted in any position; the compiler should check the category of the escaped character.
fragment IdentifierStartCharacter
	: [\p{Lu}\p{Ll}\p{Lt}\p{Lm}\p{Lo}\p{Nl}]
	| '_'
	| UnicodeEscapeSequence
	;

fragment IdentifierPartCharacter
	: [\p{Lu}\p{Ll}\p{Lt}\p{Lm}\p{Lo}\p{Nl}\p{Nd}\p{Pc}\p{Mn}\p{Mc}\p{Cf}]
	| UnicodeEscapeSequence
	;

fragment UnicodeEscapeSequence
	: '^u' HexDigit HexDigit HexDigit HexDigit
	| '^U' HexDigit HexDigit HexDigit HexDigit HexDigit HexDigit HexDigit HexDigit
	;

fragment HexDigit : [0-9] | [A-F] | [a-f];