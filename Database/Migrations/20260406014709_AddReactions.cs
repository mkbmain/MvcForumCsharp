using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MvcForum.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddReactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "emojis",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    character = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("emojis_pkey", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "emojis",
                columns: new[] { "character", "name", "sort_order" },
                values: new object[,]
                {
                    { "👍", "thumbs_up",    (short)1  },
                    { "👎", "thumbs_down",  (short)2  },
                    { "❤️", "heart",        (short)3  },
                    { "😂", "laughing",     (short)4  },
                    { "😮", "surprised",    (short)5  },
                    { "😢", "sad",          (short)6  },
                    { "🔥", "fire",         (short)7  },
                    { "🎉", "party",        (short)8  },
                    { "👀", "eyes",         (short)9  },
                    { "💯", "hundred",      (short)10 },
                    { "🤔", "confused",     (short)11 },
                    { "😭", "crying",       (short)12 }
                });

            migrationBuilder.CreateTable(
                name: "post_reactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    emoji_id = table.Column<short>(type: "smallint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("post_reactions_pkey", x => x.id);
                    table.ForeignKey(
                        name: "post_reactions_emoji_id_fkey",
                        column: x => x.emoji_id,
                        principalTable: "emojis",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "post_reactions_post_id_fkey",
                        column: x => x.post_id,
                        principalTable: "posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "post_reactions_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reply_reactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    reply_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    emoji_id = table.Column<short>(type: "smallint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("reply_reactions_pkey", x => x.id);
                    table.ForeignKey(
                        name: "reply_reactions_emoji_id_fkey",
                        column: x => x.emoji_id,
                        principalTable: "emojis",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "reply_reactions_reply_id_fkey",
                        column: x => x.reply_id,
                        principalTable: "replies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "reply_reactions_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "emojis_character_key",
                table: "emojis",
                column: "character",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_post_reactions_emoji_id",
                table: "post_reactions",
                column: "emoji_id");

            migrationBuilder.CreateIndex(
                name: "IX_post_reactions_post_id",
                table: "post_reactions",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "post_reactions_user_id_post_id_key",
                table: "post_reactions",
                columns: new[] { "user_id", "post_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reply_reactions_emoji_id",
                table: "reply_reactions",
                column: "emoji_id");

            migrationBuilder.CreateIndex(
                name: "IX_reply_reactions_reply_id",
                table: "reply_reactions",
                column: "reply_id");

            migrationBuilder.CreateIndex(
                name: "reply_reactions_user_id_reply_id_key",
                table: "reply_reactions",
                columns: new[] { "user_id", "reply_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "post_reactions");

            migrationBuilder.DropTable(
                name: "reply_reactions");

            migrationBuilder.DeleteData(
                table: "emojis",
                keyColumn: "id",
                keyValues: new object[] { (short)1, (short)2, (short)3, (short)4, (short)5, (short)6, (short)7, (short)8, (short)9, (short)10, (short)11, (short)12 });

            migrationBuilder.DropTable(
                name: "emojis");
        }
    }
}
