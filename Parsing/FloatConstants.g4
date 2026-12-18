grammar FloatConstants;

declarationUnit
    : declaration EOF
    ;

declaration
    : specifier type constList SEMI
    ;

specifier
    : CONST
    | CONSTEXPR
    ;

type
    : FLOAT
    | DOUBLE
    | LONG DOUBLE
    ;

constList
    : constant (COMMA constant)*
    ;

constant
    : IDENTIFIER ASSIGN value
    ;

value
    : SIGN? FLOAT_LITERAL
    ;


CONST       : 'const';
CONSTEXPR   : 'constexpr';
FLOAT       : 'float';
DOUBLE      : 'double';
LONG        : 'long';
SEMI        : ';';
COMMA       : ',';
ASSIGN      : '=';
SIGN        : [+-];

FLOAT_LITERAL
    : DIGITS '.' DIGITS? EXPONENT? SUFFIX?
    | '.' DIGITS EXPONENT? SUFFIX?
    | DIGITS EXPONENT SUFFIX?
    ;


INVALID_EXPONENT
    : DIGITS '.'? [eE] [+-]?
    ;

INTEGER_LITERAL : DIGITS;
DOT             : '.';
IDENTIFIER      : [a-zA-Z_] [a-zA-Z_0-9]*;

LINE_COMMENT   : '//' ~[\r\n]* -> skip;
BLOCK_COMMENT  : '/*' .*? '*/' -> skip;
STRING_LITERAL : '"' ('\\' . | ~["\\])* '"' -> skip;
CHAR_LITERAL   : '\'' ('\\' . | ~['\\])* '\'' -> skip;
WS             : [ \t\r\n]+ -> skip;
OTHER          : .;

fragment DIGITS   : [0-9]+;
fragment EXPONENT : [eE] [+-]? DIGITS;
fragment SUFFIX   : [fFlL];
