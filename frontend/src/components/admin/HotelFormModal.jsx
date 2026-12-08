import { useEffect, useState } from "react";
import {
  Alert,
  Box,
  AlertIcon,
  Button,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  HStack,
  Icon,
  Input,
  Modal,
  ModalBody,
  ModalCloseButton,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalOverlay,
  Select,
  SimpleGrid,
  Stack,
  Text,
  Textarea,
} from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import ImagePicker from "./ImagePicker";
import ServicesEditor, { serviceError } from "./ServicesEditor";
import LocationPicker from "../map/LocationPicker";
import { COUNTRIES } from "../../constants/countries";
import { adminCreateHotel, adminUpdateHotel } from "../../services/admin";

const EMPTY = {
  name: "",
  description: "",
  rating: 3,
  services: {},
  country: "",
  state: "",
  city: "",
  street: "",
  postalCode: "",
  latitude: null,
  longitude: null,
};

const parseAddress = (json) => {
  try {
    return JSON.parse(json) || {};
  } catch {
    return {};
  }
};

// Same limits as CreateHotelCommandValidator / AddressValidator on the backend.
const validate = (v, isEdit, fileCount) => ({
  name: (!v.name.trim() && "Enter the hotel name") || (v.name.length > 100 && "Max 100 characters"),
  // The database column holds 2000 characters.
  description: (!v.description.trim() && "Describe the hotel") || (v.description.length > 2000 && "Max 2000 characters"),
  country: !v.country && "Choose a country",
  state: (!v.state.trim() && "Enter the region / state") || (v.state.length > 100 && "Max 100 characters"),
  city: (!v.city.trim() && "Enter the city") || (v.city.length > 100 && "Max 100 characters"),
  street: (!v.street.trim() && "Enter the street") || (v.street.length > 200 && "Max 200 characters"),
  postalCode: (!v.postalCode.trim() && "Enter the postal code") || (v.postalCode.length > 20 && "Max 20 characters"),
  images: !isEdit && fileCount === 0 && "Add at least one photo",
  services: Object.values(v.services).some(serviceError) && "Check the prices of the facilities",
});

/** Create a hotel (hotel = null) or edit one (hotel = API hotel details). */
function HotelFormModal({ isOpen, onClose, hotel, onSaved }) {
  const isEdit = Boolean(hotel);
  const [values, setValues] = useState(EMPTY);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [filledFromMap, setFilledFromMap] = useState(false);

  useEffect(() => {
    if (!isOpen) return;
    const a = hotel ? parseAddress(hotel.jsonAddress) : {};
    setValues(
      hotel
        ? {
            name: hotel.name ?? "",
            description: hotel.description ?? "",
            rating: hotel.rating || 3,
            services: Object.fromEntries(
              (hotel.services ?? []).map((s) => [s.type, { price: s.price, description: s.description ?? "" }])
            ),
            country: a.Country ?? "",
            state: a.State ?? "",
            city: a.City ?? "",
            street: a.Street ?? "",
            postalCode: a.PostalCode ?? "",
            latitude: hotel.latitude ?? null,
            longitude: hotel.longitude ?? null,
          }
        : EMPTY
    );
    setFiles([]);
    setTouched({});
    setError("");
    setFilledFromMap(false);
  }, [isOpen, hotel]);

  const errors = validate(values, isEdit, files.length);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);

  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((t) => ({ ...t, [name]: true })),
  });

  const countries = values.country && !COUNTRIES.includes(values.country) ? [values.country, ...COUNTRIES] : COUNTRIES;

  const point = values.latitude != null && values.longitude != null ? { latitude: values.latitude, longitude: values.longitude } : null;
  const setPoint = (p) => setValues((v) => ({ ...v, latitude: p?.latitude ?? null, longitude: p?.longitude ?? null }));

  // The pin moved: take the address from the map. Parts the map doesn't know (often the postal code)
  // keep what was typed, and the admin can correct anything afterwards.
  const fillAddress = (found) => {
    const country = COUNTRIES.find((c) => c.toLowerCase() === found.country?.toLowerCase()) ?? found.country;
    const take = (next, current, max) => (next ? next.slice(0, max) : current);
    setValues((v) => ({
      ...v,
      country: take(country, v.country, 100),
      state: take(found.state, v.state, 100),
      city: take(found.city, v.city, 100),
      street: take(found.street, v.street, 200),
      postalCode: take(found.postalCode, v.postalCode, 20),
    }));
    setTouched((t) => ({ ...t, country: true, state: true, city: true, street: true, postalCode: true }));
    setFilledFromMap(true);
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      return;
    }

    // Field names match CreateHotelForm / UpdateHotelForm on the backend.
    const data = new FormData();
    data.append("Name", values.name.trim());
    data.append("Description", values.description.trim());
    data.append("Rating", values.rating);
    // A multipart form can't carry a list of objects, so the services go as JSON (see CreateHotelForm).
    data.append(
      "Services",
      JSON.stringify(
        Object.entries(values.services).map(([type, s]) => ({
          type,
          price: Number(s.price) || 0,
          description: s.description?.trim() || null,
        }))
      )
    );
    data.append("Country", values.country);
    data.append("State", values.state.trim());
    data.append("City", values.city.trim());
    data.append("Street", values.street.trim());
    data.append("PostalCode", values.postalCode.trim());
    if (values.latitude != null && values.longitude != null) {
      data.append("Latitude", String(values.latitude));
      data.append("Longitude", String(values.longitude));
    }
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = isEdit ? await adminUpdateHotel(hotel.id, data) : await adminCreateHotel(data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    onSaved(isEdit ? "Hotel updated" : "Hotel created");
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={saving ? () => {} : onClose} size="3xl" scrollBehavior="inside">
      <ModalOverlay backdropFilter="blur(2px)" />
      <ModalContent as="form" onSubmit={handleSubmit} borderRadius="2xl" noValidate>
        <ModalHeader>{isEdit ? `Edit “${hotel.name}”` : "New hotel"}</ModalHeader>
        <ModalCloseButton isDisabled={saving} />
        <ModalBody>
          <Stack spacing={5}>
            <FormControl isRequired isInvalid={invalid("name")}>
              <FormLabel fontSize="sm">Name</FormLabel>
              <Input {...field("name")} maxLength={100} autoFocus />
              <FormErrorMessage>{errors.name}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired isInvalid={invalid("description")}>
              <FormLabel fontSize="sm">Description</FormLabel>
              <Textarea {...field("description")} rows={5} maxLength={2000} />
              <FormHelperText textAlign="right">{values.description.length} / 2000</FormHelperText>
              <FormErrorMessage>{errors.description}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired>
              <FormLabel fontSize="sm">Hotel class</FormLabel>
              <HStack spacing={1}>
                {[1, 2, 3, 4, 5].map((r) => (
                  <Button
                    key={r}
                    size="sm"
                    variant="ghost"
                    px={1}
                    minW={8}
                    onClick={() => setValues((v) => ({ ...v, rating: r }))}
                    aria-label={`${r} star${r > 1 ? "s" : ""}`}
                    aria-pressed={values.rating === r}
                  >
                    <Icon as={FaStar} boxSize={5} color={r <= values.rating ? "accent.400" : "gray.300"} />
                  </Button>
                ))}
                <Text fontSize="sm" color="gray.500" pl={1}>
                  {values.rating} / 5
                </Text>
              </HStack>
            </FormControl>

            <FormControl isInvalid={Boolean(errors.services)}>
              <FormLabel fontSize="sm">Facilities</FormLabel>
              <FormHelperText mt={0} mb={2}>
                Tick what the hotel offers. Leave the price at 0 if it is included in the room price.
              </FormHelperText>
              <ServicesEditor value={values.services} onChange={(services) => setValues((v) => ({ ...v, services }))} />
              <FormErrorMessage>{errors.services}</FormErrorMessage>
            </FormControl>

            <Box pt={2}>
              <Text fontWeight="semibold">Location on the map</Text>
              <Text fontSize="sm" color="gray.500">
                Find the hotel or click the map. The address below is filled in from the pin.
              </Text>
            </Box>
            {isOpen && <LocationPicker value={point} onChange={setPoint} onAddressFound={fillAddress} />}

            <HStack justify="space-between" pt={2}>
              <Text fontWeight="semibold">Address</Text>
              {filledFromMap && (
                <Text fontSize="xs" color="brand.600" bg="brand.50" px={2} py={0.5} borderRadius="full">
                  Filled from the map — check it
                </Text>
              )}
            </HStack>
            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired isInvalid={invalid("country")}>
                <FormLabel fontSize="sm">Country</FormLabel>
                <Select {...field("country")} placeholder="Choose a country">
                  {countries.map((c) => (
                    <option key={c} value={c}>
                      {c}
                    </option>
                  ))}
                </Select>
                <FormErrorMessage>{errors.country}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("state")}>
                <FormLabel fontSize="sm">Region / state</FormLabel>
                <Input {...field("state")} maxLength={100} />
                <FormErrorMessage>{errors.state}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("city")}>
                <FormLabel fontSize="sm">City</FormLabel>
                <Input {...field("city")} maxLength={100} />
                <FormErrorMessage>{errors.city}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("postalCode")}>
                <FormLabel fontSize="sm">Postal code</FormLabel>
                <Input {...field("postalCode")} maxLength={20} />
                <FormErrorMessage>{errors.postalCode}</FormErrorMessage>
              </FormControl>
            </SimpleGrid>
            <FormControl isRequired isInvalid={invalid("street")}>
              <FormLabel fontSize="sm">Street and building</FormLabel>
              <Input {...field("street")} maxLength={200} />
              <FormErrorMessage>{errors.street}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <FormLabel fontSize="sm">Photos</FormLabel>
              <ImagePicker files={files} onChange={setFiles} existing={hotel?.images?.filter(Boolean) ?? []} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>

            {error && (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {error}
              </Alert>
            )}
          </Stack>
        </ModalBody>
        <ModalFooter gap={3}>
          <Button variant="ghost" onClick={onClose} isDisabled={saving}>
            Cancel
          </Button>
          <Button type="submit" isLoading={saving} loadingText={files.length ? "Uploading photos…" : "Saving…"}>
            {isEdit ? "Save changes" : "Create hotel"}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default HotelFormModal;
