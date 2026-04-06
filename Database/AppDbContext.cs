using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using MvcForum.Database.Entities;

namespace MvcForum.Database;

public partial class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<MagicLinkToken> MagicLinkTokens { get; set; }

    public virtual DbSet<RefreshToken> RefreshTokens { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<ModPermissions> ModPermissions { get; set; }

    public virtual DbSet<UserTimeout> UserTimeouts { get; set; }

    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<Post> Posts { get; set; }

    public virtual DbSet<Reply> Replies { get; set; }

    public virtual DbSet<Emoji> Emojis { get; set; }

    public virtual DbSet<PostReaction> PostReactions { get; set; }

    public virtual DbSet<ReplyReaction> ReplyReactions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pgcrypto");

        modelBuilder.Entity<MagicLinkToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("magic_link_tokens_pkey");

            entity.ToTable("magic_link_tokens");

            entity.HasIndex(e => e.Token, "ix_magic_link_tokens_token");

            entity.HasIndex(e => e.Token, "magic_link_tokens_token_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.Token).HasColumnName("token");
            entity.Property(e => e.UsedAt).HasColumnName("used_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.MagicLinkTokens)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("magic_link_tokens_user_id_fkey");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("refresh_tokens_pkey");

            entity.ToTable("refresh_tokens");

            entity.HasIndex(e => e.Token, "ix_refresh_tokens_token");

            entity.HasIndex(e => e.Token, "refresh_tokens_token_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Property(e => e.Token).HasColumnName("token");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.RefreshTokens)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("refresh_tokens_user_id_fkey");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(255)
                .HasColumnName("email");
            entity.Property(e => e.Role)
                .HasColumnName("role")
                .HasDefaultValue(Role.Creator)
                .HasConversion<string>();
            entity.Property(e => e.IsBanned)
                .HasColumnName("is_banned")
                .HasDefaultValue(false);
        });

        modelBuilder.Entity<ModPermissions>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("mod_permissions_pkey");

            entity.ToTable("mod_permissions");

            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.MaxTimeoutHours)
                .HasColumnName("max_timeout_hours")
                .HasDefaultValue(48);
            entity.Property(e => e.MaxSoftDeleteHours)
                .HasColumnName("max_soft_delete_hours")
                .HasDefaultValue(48);

            entity.HasOne(d => d.User)
                .WithOne(p => p.ModPermissions)
                .HasForeignKey<ModPermissions>(d => d.UserId)
                .HasConstraintName("mod_permissions_user_id_fkey");
        });

        modelBuilder.Entity<UserTimeout>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("user_timeouts_pkey");

            entity.ToTable("user_timeouts");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.IssuedById).HasColumnName("issued_by_id");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasOne(d => d.User)
                .WithMany(p => p.ReceivedTimeouts)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("user_timeouts_user_id_fkey");

            entity.HasOne(d => d.IssuedBy)
                .WithMany(p => p.IssuedTimeouts)
                .HasForeignKey(d => d.IssuedById)
                .HasConstraintName("user_timeouts_issued_by_id_fkey");
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("categories_pkey");

            entity.ToTable("categories");

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();
            entity.Property(e => e.Name)
                .HasMaxLength(100)
                .HasColumnName("name");
            entity.Property(e => e.Slug)
                .HasMaxLength(100)
                .HasColumnName("slug");
            entity.HasIndex(e => e.Slug, "categories_slug_key").IsUnique();
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
        });

        modelBuilder.Entity<Post>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("posts_pkey");

            entity.ToTable("posts");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.Title)
                .HasMaxLength(150)
                .HasColumnName("title");
            entity.Property(e => e.Body)
                .HasMaxLength(5000)
                .HasColumnName("body");
            entity.Property(e => e.LastActivityAt).HasColumnName("last_activity_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Category)
                .WithMany(p => p.Posts)
                .HasForeignKey(d => d.CategoryId)
                .HasConstraintName("posts_category_id_fkey");

            entity.HasOne(d => d.Author)
                .WithMany(p => p.Posts)
                .HasForeignKey(d => d.AuthorId)
                .HasConstraintName("posts_author_id_fkey");
        });

        modelBuilder.Entity<Reply>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("replies_pkey");

            entity.ToTable("replies");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.Body)
                .HasMaxLength(5000)
                .HasColumnName("body");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Post)
                .WithMany(p => p.Replies)
                .HasForeignKey(d => d.PostId)
                .HasConstraintName("replies_post_id_fkey");

            entity.HasOne(d => d.Author)
                .WithMany(p => p.Replies)
                .HasForeignKey(d => d.AuthorId)
                .HasConstraintName("replies_author_id_fkey");
        });

        modelBuilder.Entity<Emoji>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("emojis_pkey");

            entity.ToTable("emojis");

            entity.HasIndex(e => e.Character, "emojis_character_key").IsUnique();

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();
            entity.Property(e => e.Character)
                .HasMaxLength(10)
                .HasColumnName("character");
            entity.Property(e => e.Name)
                .HasMaxLength(50)
                .HasColumnName("name");
            entity.Property(e => e.SortOrder)
                .HasColumnName("sort_order");
        });

        modelBuilder.Entity<PostReaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("post_reactions_pkey");

            entity.ToTable("post_reactions");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.EmojiId).HasColumnName("emoji_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasIndex(e => new { e.UserId, e.PostId }, "post_reactions_user_id_post_id_key").IsUnique();

            entity.HasOne(d => d.Post)
                .WithMany()
                .HasForeignKey(d => d.PostId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("post_reactions_post_id_fkey");

            entity.HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("post_reactions_user_id_fkey");

            entity.HasOne(d => d.Emoji)
                .WithMany()
                .HasForeignKey(d => d.EmojiId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("post_reactions_emoji_id_fkey");
        });

        modelBuilder.Entity<ReplyReaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("reply_reactions_pkey");

            entity.ToTable("reply_reactions");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.ReplyId).HasColumnName("reply_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.EmojiId).HasColumnName("emoji_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");

            entity.HasIndex(e => new { e.UserId, e.ReplyId }, "reply_reactions_user_id_reply_id_key").IsUnique();

            entity.HasOne(d => d.Reply)
                .WithMany()
                .HasForeignKey(d => d.ReplyId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("reply_reactions_reply_id_fkey");

            entity.HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("reply_reactions_user_id_fkey");

            entity.HasOne(d => d.Emoji)
                .WithMany()
                .HasForeignKey(d => d.EmojiId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("reply_reactions_emoji_id_fkey");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
