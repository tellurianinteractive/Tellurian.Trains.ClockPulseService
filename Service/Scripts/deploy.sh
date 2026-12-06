#!/bin/bash

# Help function
show_usage() {
    echo "Usage: $0 [-d <install_dir>] [-i] [-u <user>]"
    echo "Options:"
    echo "  -d  Installation directory (default: /opt/clockpulse)"
    echo "  -i  Install as system service and start it"
    echo "  -u  User to run service as (default: current user)"
    exit 1
}

# Parse command line arguments
INSTALL_DIR="/opt/clockpulse"  # Default value
INSTALL_SERVICE=false
SERVICE_USER=$(whoami)  # Default to current user

while getopts "d:iu:" opt; do
    case $opt in
        d) INSTALL_DIR="$OPTARG" ;;
        i) INSTALL_SERVICE=true ;;
        u) SERVICE_USER="$OPTARG" ;;
        ?) show_usage ;;
    esac
done

# Get script location
SCRIPT_DIR="$(dirname "$(readlink -f "$0")")"

# Create installation directory and set permissions
echo "Setting up installation directory..."
sudo mkdir -p "$INSTALL_DIR"
sudo chown "$SERVICE_USER:$SERVICE_USER" "$INSTALL_DIR"

# Stop a running service, so its executable can be replaced
SERVICE_WAS_ACTIVE=false
if command -v systemctl >/dev/null 2>&1 && systemctl is-active --quiet clockpulse.service; then
    echo "Stopping running service..."
    sudo systemctl stop clockpulse.service
    SERVICE_WAS_ACTIVE=true
fi

# Copy files; an existing appsettings.json is kept, because it holds this installation's settings
echo "Copying application files..."
sudo cp "$SCRIPT_DIR/Tellurian.Trains.ClockPulseApp.Service" "$INSTALL_DIR/"
if [ -f "$INSTALL_DIR/appsettings.json" ]; then
    sudo cp "$SCRIPT_DIR/appsettings.json" "$INSTALL_DIR/appsettings.json.new"
    echo "Kept your appsettings.json. The new default settings are in appsettings.json.new, to compare with."
else
    sudo cp "$SCRIPT_DIR/appsettings.json" "$INSTALL_DIR/"
fi
sudo chown "$SERVICE_USER:$SERVICE_USER" "$INSTALL_DIR"/*

# Set execute permissions
echo "Setting permissions..."
sudo chmod +x "$INSTALL_DIR/Tellurian.Trains.ClockPulseApp.Service"

if [ "$INSTALL_SERVICE" = true ]; then
    # Create systemd service file
    echo "Creating systemd service..."
    sudo tee /etc/systemd/system/clockpulse.service << EOF
[Unit]
Description=Clock Integration Service
After=network.target

[Service]
Type=simple
User=$SERVICE_USER
WorkingDirectory=$INSTALL_DIR
ExecStart=$INSTALL_DIR/Tellurian.Trains.ClockPulseApp.Service
Restart=always
RestartSec=10

[Install]
WantedBy=multi-user.target
EOF

    # Reload systemd and enable service
    echo "Configuring service..."
    sudo systemctl daemon-reload
    sudo systemctl enable clockpulse.service
    sudo systemctl restart clockpulse.service

    echo "Installation complete! The service is running."
    echo "Service management commands:"
    echo "  Start:  sudo systemctl start clockpulse.service"
    echo "  Stop:   sudo systemctl stop clockpulse.service"
    echo "  Status: sudo systemctl status clockpulse.service"
    echo "  Logs:   sudo journalctl -u clockpulse.service -f"
elif [ "$SERVICE_WAS_ACTIVE" = true ]; then
    echo "Starting service again..."
    sudo systemctl start clockpulse.service
    echo "Update complete!"
else
    echo "Installation complete!"
    echo "To run the service manually:"
    echo "  cd $INSTALL_DIR"
    echo "  ./Tellurian.Trains.ClockPulseApp.Service"
fi
