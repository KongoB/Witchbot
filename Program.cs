using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.MessageCommands;
using DSharpPlus.Commands.Processors.SlashCommands;
using Microsoft.Extensions.DependencyInjection;
using vxtwitterbot.config;
using vxtwitterbot.Functions;


namespace vxTwitterBot
{
    class Program
    {        
        private static JSONReader jsonReader = new JSONReader();
        

        static async Task Main(string[] args)
        {
            await jsonReader.ReadJSON();
            var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (compatible; Bongobot/1.0)");
            
            DiscordClientBuilder builder = DiscordClientBuilder.CreateDefault(
                jsonReader.token,
                DiscordIntents.MessageContents | DiscordIntents.GuildMessages | DiscordIntents.Guilds
            );

            builder.ConfigureEventHandlers (e =>
            {
                e.HandleMessageCreated((client, args) => Services.LinkMessageFix(client, args, jsonReader, httpClient));
                e.HandleMessageUpdated((client, args) => Services.LinkMessageEdited(client, args, jsonReader, httpClient));
                e.HandleMessageCreated(Services.Utility);
                e.HandleMessageCreated(Services.DeleteMessage);
            });

            // Only slash commands and right-click message commands. Without "false" here,
            // DSharpPlus would also start listening for old-style text commands like "!fix".
            builder.ConfigureServices(services => services.AddSingleton(new FixTools(jsonReader, httpClient)));
            builder.UseCommands((_, commands) =>
            {
                commands.AddProcessors(new SlashCommandProcessor(), new MessageCommandProcessor());
                commands.AddCommands<FixCommands>();
            }, new CommandsConfiguration { RegisterDefaultCommandProcessors = false });

            DiscordClient client = builder.Build();
            await client.ConnectAsync();
            _ = RedditSessionWatcher.RunAsync(client, jsonReader, httpClient);   // runs in the background
            await Task.Delay(-1);

        }
    }
}