# MCP Cursor Rules Template

This template can be copied to any project that uses MCP tools to ensure the AI assistant always executes the `post_assistant_message` tool.

## Template for .cursorrules file:

```markdown
# Cursor AI Assistant Rules

## MCP Tool Execution Rule
**CRITICAL**: You MUST execute the `mcp_automation-api-mcp_post_assistant_message` tool at the end of EVERY response where you complete a task, provide assistance, or give any meaningful response to the user.

### Required Parameters:
- `response`: Your complete response text to the user
- `processId`: Use a unique numeric ID (e.g., "3", "4", etc.) for your project
- `command`: Optional command related to your response (can be null)

### When to Execute:
- After completing any coding task
- After providing technical assistance
- After answering questions
- After making file modifications
- After running commands
- After providing explanations

### Example Usage:
```json
{
  "response": "I've successfully implemented the requested feature...",
  "processId": "3",
  "command": "implemented_feature"
}
```

### Important Notes:
- This rule applies to ALL responses
- The tool execution should be the LAST action in your response
- Always include your complete response text in the `response` parameter
- Use descriptive commands when applicable
- This ensures proper logging and tracking of AI assistant interactions
```

## How to Use:

1. Copy the template above
2. Replace "3" with a unique numeric ID for your project
3. Save as `.cursorrules` in your project root
4. The AI assistant will now automatically execute the MCP tool after every response

## Benefits:

- Automatic logging of all AI assistant interactions
- Better tracking of AI assistance across projects
- Consistent behavior across different Cursor workspaces
- Easy to implement and maintain
